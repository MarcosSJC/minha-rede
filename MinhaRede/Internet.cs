using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MinhaRede;

/// <summary>Causa: "internet" (o roteador respondia), "casa" (nem o roteador), "falhando" ou "semUso" (uma das saídas).</summary>
internal sealed class Queda
{
  public DateTime De { get; set; }
  public DateTime Ate { get; set; }
  public string Causa { get; set; } = "internet";
  public bool Aberta { get; set; }
  /// <summary>O PC dormiu ou o app fechou durante a queda: não se sabe quando ela acabou.</summary>
  public bool FimIncerto { get; set; }
}

/// <summary>Uma das internets da casa, reconhecida pelo segundo salto do caminho (o modem ou a operadora).</summary>
internal sealed class Saida
{
  public string Ip { get; set; } = "";
  public string? Nome { get; set; }
  public DateTime Primeira { get; set; }
  public DateTime Ultima { get; set; }
  public DateTime? UltimaOk { get; set; }
  /// <summary>"funcionando", "falhando" (o roteador manda por ela e não volta nada) ou "semUso" (o roteador parou de usá-la).</summary>
  public string Estado { get; set; } = "funcionando";
  public List<Queda> Quedas { get; set; } = [];
}

/// <summary>Um teste: um endereço público, por qual saída foi e se respondeu.</summary>
internal sealed record Sonda (string Destino, string? Saida, bool Ok, int? Ms);

/// <summary>Regras das quedas. Não toca na rede, por isso dá para testar.</summary>
internal sealed class RegrasInternet
{
  /// <summary>Rodadas que decidem o estado de uma saída: cerca de 1 minuto.</summary>
  private const int Janela = 4;
  private readonly Dados _dados;
  private readonly Action<DateTime, string> _registrar;
  private DateTime _ultima;
  private DateTime? _suspeita, _voltou;
  private int _casa;
  private readonly Dictionary<string, Queue<(int N, int Ok)>> _rodadas = [];
  private readonly Queue<Dictionary<string, int>> _uso = new ();
  private readonly Dictionary<string, Queue<int>> _ms = [];

  /// <summary>"vendo", "ok", "internet", "casa" ou "pausa".</summary>
  internal string Estado { get; private set; } = "vendo";
  internal List<Aviso> Avisos { get; } = [];
  internal Queda? Atual => _dados.Quedas.Find (q => q.Aberta);
  /// <summary>Há algo a confirmar: vale perguntar de novo mais cedo.</summary>
  internal bool Atento => _suspeita is not null || Atual is not null;

  internal RegrasInternet (Dados dados, Action<DateTime, string> registrar)
  {
    (_dados, _registrar) = (dados, registrar);
    Interromper ();
  }

  internal static string NomeDe (Saida s, List<Saida> todas) => s.Nome ?? Palpite (s, todas) ?? "Internet " + (todas.IndexOf (s) + 1);

  /// <summary>192.168.15.1 é o endereço de fábrica dos modems da Vivo. Com duas saídas e uma delas Vivo, a outra é a Claro, que você citou.</summary>
  internal static string? Palpite (Saida s, List<Saida> todas)
  {
    if (s.Ip == "192.168.15.1") return "Vivo";
    return todas.Count == 2 && todas.Any (x => x != s && x.Ip == "192.168.15.1") ? "Claro" : null;
  }

  internal (double Parte, int? Ms) Uso (Saida s)
  {
    var total = _uso.Sum (r => r.Values.Sum ());
    var ms = _ms.GetValueOrDefault (s.Ip)?.Order ().ToList ();
    return (total == 0 ? 0 : _uso.Sum (r => r.GetValueOrDefault (s.Ip)) / (double)total, ms is { Count: > 0 } ? ms[ms.Count / 2] : null);
  }

  private void Interromper ()
  {
    foreach (var q in _dados.Quedas.Concat (_dados.Saidas.SelectMany (s => s.Quedas)).Where (q => q.Aberta)) (q.Aberta, q.FimIncerto) = (false, true);
    (_suspeita, _voltou, _casa) = (null, null, 0);
    _rodadas.Clear ();
  }

  /// <summary>Uma medição. Devolve verdadeiro quando algo mudou.</summary>
  internal bool Amostra (string s, DateTime agora, List<Sonda>? sondas = null)
  {
    var antes = Estado + string.Join (",", _dados.Saidas.Select (x => x.Estado));
    if (_ultima != default && agora - _ultima > TimeSpan.FromSeconds (90)) Interromper ();
    _ultima = agora;
    if (s == "pausa")
    {
      Interromper ();
      Estado = s;
      return Estado + string.Join (",", _dados.Saidas.Select (x => x.Estado)) != antes;
    }
    Periodo.Marcar (_dados.VigiasInternet, agora);
    _dados.Quedas.RemoveAll (x => agora - x.Ate > TimeSpan.FromDays (90));
    Geral (s, agora);
    if (s != "casa" && sondas is not null) Saidas (sondas, agora);
    return Estado + string.Join (",", _dados.Saidas.Select (x => x.Estado)) != antes;
  }

  private void Geral (string s, DateTime agora)
  {
    var q = Atual;
    if (s == "ok")
    {
      (_suspeita, _casa) = (null, 0);
      if (q is null) Estado = "ok";
      else if (_voltou is null) _voltou = agora;
      else
      {
        (q.Ate, q.Aberta, _voltou, Estado) = (_voltou.Value, false, null, "ok");
        var t = Duracao (q.Ate - q.De);
        if (q.Causa == "internet") _registrar (q.Ate, $"A internet voltou, depois de {t}");
        if (_dados.AlarmeInternet) Avisos.Add (new ("A internet voltou", $"Ficou fora das {q.De:HH\\hmm} às {q.Ate:HH\\hmm} ({t})."));
      }
      return;
    }
    _voltou = null;
    _casa = s == "casa" ? _casa + 1 : 0;
    if (q is not null)
    {
      q.Ate = agora;
      // O roteador que está reiniciando ainda responde por alguns segundos: a causa pode mudar para "casa".
      if (_casa >= 2) q.Causa = Estado = "casa";
    }
    else if (_suspeita is not { } de) _suspeita = agora;
    else
    {
      _dados.Quedas.Add (new Queda { De = de, Ate = agora, Causa = s, Aberta = true });
      (_suspeita, Estado) = (null, s);
      if (s == "internet") _registrar (de, "A internet caiu");
      if (_dados.AlarmeInternet)
        Avisos.Add (s == "internet" ? new ("A internet caiu", $"Desde as {de:HH\\hmm}. O roteador responde, então parece ser o modem ou a operadora.")
            : new ("O roteador parou de responder", $"Desde as {de:HH\\hmm}. O problema parece ser dentro de casa."));
    }
  }

  /// <summary>Por qual saída cada teste foi. Teste que não disse a saída não conta.</summary>
  private void Saidas (List<Sonda> sondas, DateTime agora)
  {
    var rodada = new Dictionary<string, int> ();
    foreach (var g in sondas.Where (x => x.Saida is not null).GroupBy (x => x.Saida!))
    {
      if (_dados.Saidas.Find (x => x.Ip == g.Key) is not { } s)
      {
        s = new Saida { Ip = g.Key, Primeira = agora };
        if (_dados.Saidas.Count > 0) _registrar (agora, $"Apareceu outra saída de internet: {g.Key}");
        _dados.Saidas.Add (s);
      }
      s.Ultima = agora;
      var ok = g.Count (x => x.Ok);
      if (ok > 0) s.UltimaOk = agora;
      rodada[g.Key] = g.Count ();
      var ms = _ms.TryGetValue (g.Key, out var m) ? m : _ms[g.Key] = new Queue<int> ();
      foreach (var x in g.Where (x => x.Ms is not null)) { ms.Enqueue (x.Ms!.Value); if (ms.Count > 30) ms.Dequeue (); }
      (_rodadas.TryGetValue (g.Key, out var r) ? r : _rodadas[g.Key] = new ()).Enqueue ((g.Count (), ok));
    }
    if (rodada.Count == 0) return; // nenhum teste disse a saída: não dá para concluir nada
    _uso.Enqueue (rodada);
    if (_uso.Count > 240) _uso.Dequeue ();
    _dados.Saidas.RemoveAll (x => agora - x.Ultima > TimeSpan.FromDays (30));
    foreach (var s in _dados.Saidas)
    {
      var r = _rodadas.TryGetValue (s.Ip, out var q) ? q : _rodadas[s.Ip] = new ();
      if (!rodada.ContainsKey (s.Ip)) r.Enqueue ((0, 0));
      while (r.Count > Janela) r.Dequeue ();
      s.Quedas.RemoveAll (x => agora - x.Ate > TimeSpan.FromDays (90));
      var aberta = s.Quedas.Find (x => x.Aberta);
      if (aberta is not null) aberta.Ate = agora;
      if (r.Count < Janela) continue;
      var novo = r.Any (x => x.Ok > 0) ? "funcionando" : r.Any (x => x.N > 0) ? "falhando" : "semUso";
      if (novo == s.Estado && (novo == "funcionando") == (aberta is null)) continue;
      var nome = NomeDe (s, _dados.Saidas);
      if (novo == "funcionando")
      {
        if (aberta is not null)
        {
          (aberta.Ate, aberta.Aberta) = (agora, false);
          var t = Duracao (aberta.Ate - aberta.De);
          _registrar (agora, $"{nome} voltou, depois de {t}");
          if (_dados.AlarmeInternet) Avisos.Add (new ($"{nome} voltou", $"Ficou fora das {aberta.De:HH\\hmm} às {agora:HH\\hmm} ({t})."));
        }
      }
      else if (aberta is null)
      {
        var de = s.UltimaOk ?? agora;
        s.Quedas.Add (new Queda { De = de, Ate = agora, Causa = novo, Aberta = true });
        var outras = _dados.Saidas.Where (x => x != s && x.Estado == "funcionando").Select (x => NomeDe (x, _dados.Saidas)).ToList ();
        var resto = outras.Count > 0 ? $" Tudo está indo pela {string.Join (" e ", outras)}." : "";
        _registrar (de, novo == "falhando" ? $"{nome} parou de funcionar" : $"O roteador deixou de usar a {nome}");
        if (_dados.AlarmeInternet)
          Avisos.Add (new (novo == "falhando" ? $"{nome} parou de funcionar" : $"O roteador deixou de usar a {nome}", $"Desde as {de:HH\\hmm}.{resto}"));
      }
      else aberta.Causa = novo;
      s.Estado = novo;
    }
  }

  internal static string Duracao (TimeSpan t)
  {
    if (t.TotalSeconds < 60) return "menos de 1 minuto";
    var m = (int)Math.Round (t.TotalMinutes);
    if (m < 60) return m == 1 ? "1 minuto" : $"{m} minutos";
    return $"{m / 60} h" + (m % 60 > 0 ? $" {m % 60} min" : "");
  }
}

/// <summary>Pergunta a endereços públicos conhecidos se estão aí. Não envia nada sobre a casa.</summary>
internal static class Internet
{
  /// <summary>Servidores públicos de nomes, feitos para receber muitos pedidos.</summary>
  private static readonly IPAddress[] Alvos = new[] { "1.1.1.1", "1.0.0.1", "8.8.8.8", "8.8.4.4", "9.9.9.9", "149.112.112.112", "208.67.222.222",
      "208.67.220.220", "94.140.14.14", "94.140.15.15", "76.76.2.0", "76.76.10.0" }.Select (IPAddress.Parse).ToArray ();

  internal static (string Estado, List<Sonda> Sondas) Medir (string? macDeCasa)
  {
    if (macDeCasa is null || Rede.AcharPlaca () is not { } p) return ("pausa", []);
    var mac = Rede.Mac (p, p.Roteador);
    if (mac is not null && mac != macDeCasa) return ("pausa", []); // outra rede
    var sondas = new System.Collections.Concurrent.ConcurrentBag<Sonda> ();
    Rede.EmParalelo (Alvos, Alvos.Length, a => sondas.Add (Sondar (a, p.Roteador)));
    var l = sondas.ToList ();
    if (l.Any (s => s.Ok) || Alvos.Take (3).Any (Conecta)) return ("ok", l); // há redes que bloqueiam o ping
    mac ??= Rede.Mac (p, p.Roteador);
    return (mac is null && !Rede.Ping (p.Roteador) ? "casa" : "internet", l);
  }

  /// <summary>
  ///     Um pacote que morre no segundo salto conta por onde passou: o modem de uma operadora ou da outra. O roteador
  ///     escolhe a saída a cada conexão, por isso o mesmo endereço pode ir por saídas diferentes.
  /// </summary>
  private static Sonda Sondar (IPAddress a, IPAddress roteador)
  {
#if ANDROID || IOS
    return Rede.Sondar (a, roteador);
#else
    using var p = new Ping ();
    string? saida = null;
    try
    {
      // Alguns modems deixam passar um pacote sim, outro não, sem contar o salto: tenta de novo.
      for (var i = 0; i < 2 && saida is null; i++)
        if (p.Send (a, 1200, new byte[32], new PingOptions (2, true)) is { Status: IPStatus.TtlExpired } r && !r.Address.Equals (roteador))
          saida = r.Address.ToString ();
      var f = p.Send (a, 1500);
      return new Sonda (a.ToString (), saida, f.Status == IPStatus.Success, f.Status == IPStatus.Success ? (int)f.RoundtripTime : null);
    }
    catch (PingException) { return new Sonda (a.ToString (), saida, false, null); }
#endif
  }

  private static bool Conecta (IPAddress a)
  {
    using var s = new Socket (AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
    try { return s.ConnectAsync (a, 443).Wait (1500) && s.Connected; }
    catch (AggregateException) { return false; }
  }
}

/// <summary>O que o roteador diz de cada entrada de internet, comparado com a leitura anterior.</summary>
internal static class RegrasWan
{
  /// <summary>O nome que você deu; senão o da internet que sai pelo mesmo modem; senão o da porta.</summary>
  internal static string Nome (Wan w, Dictionary<string, string> nomes, List<Saida>? saidas = null, List<Wan>? todas = null) =>
      nomes.GetValueOrDefault (w.Interface) is { Length: > 0 } n ? n : Operadora (w, saidas, todas) ?? (w.Rotulo is { Length: > 0 } r ? r : w.Interface);

  /// <summary>Porta cujo gateway é o primeiro ponto de uma internet já conhecida; com duas de cada, a que sobra é a outra.</summary>
  internal static string? Operadora (Wan w, List<Saida>? saidas, List<Wan>? todas)
  {
    if (saidas is null || saidas.Count == 0) return null;
    if (saidas.Find (s => s.Ip == w.Gateway) is { } s) return RegrasInternet.NomeDe (s, saidas);
    if (todas is { Count: 2 } && saidas.Count == 2 && todas.Find (x => x != w) is { } outra && saidas.Find (s => s.Ip == outra.Gateway) is { } sa)
      return RegrasInternet.NomeDe (saidas.Find (s => s != sa)!, saidas);
    return null;
  }

  internal static List<string> Mudancas (EstadoWan? antes, EstadoWan agora, Dictionary<string, string> nomes, List<Saida>? saidas = null)
  {
    var r = new List<string> ();
    if (antes is null) return r;
    foreach (var w in agora.Links)
      if (antes.Links.Find (x => x.Interface == w.Interface) is { } a && a.Ligada != w.Ligada)
        r.Add (w.Ligada ? $"O roteador diz que a {Nome (w, nomes, saidas, agora.Links)} voltou" : $"O roteador diz que a {Nome (w, nomes, saidas, agora.Links)} caiu");
    if (antes.Divide && !agora.Divide) r.Add ("O roteador parou de dividir as conexões entre as internets");
    if (!antes.Divide && agora.Divide) r.Add ("O roteador voltou a dividir as conexões entre as internets");
    return r;
  }
}
