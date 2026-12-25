using System.Net;

namespace MinhaRede;

/// <summary>Repete a varredura a cada minuto, em segundo plano, e entrega o resultado às regras.</summary>
internal sealed class Vigilante
{
  private readonly Lock _trava = new ();
  private readonly Arquivos _arq;
  private readonly Vigia _vigia;
  private readonly AutoResetEvent _ja = new (false);
  private readonly Dictionary<string, Pistas> _pistas = [];
  private readonly HashSet<string> _portasVistas = [];
  private readonly Dictionary<string, int> _semMac = [];
  private DateTime _ultimaEscuta, _valeApos;
  private List<Evento> _historico;
  private string _situacao = "procurando";
  private bool _verificando;
  private string? _macOutroRoteador;
  private int _falhas;
  private Dictionary<string, string> _macDoIp = [];
  private readonly HashSet<string> _comPistaNova = [];
  private int _vezObservar;
  private bool _lerRoteador = true;
  private DateTime _leuRoteador, _tentouRoteador, _tentouWan;
  private EstadoWan? _wan;
  private readonly List<Aviso> _avisosWan = [];
  internal Roteador Roteador { get; }
  internal Decos Decos { get; }
  private LeituraDecos? _ligacoes;
  private DateTime _quandoLigacoes;
  private int _falhasDecos;
  private DateTime _tentouDecos;
  private volatile bool _chegouAlguem;
  private readonly Copia _copia;
  private readonly RegrasInternet _net;
  internal string? PastaCopia => _copia.Pasta;
  private (string Id, string Estado)? _observando;

  /// <summary>No celular, só verifica com o app na tela ou numa ronda: fora disso o Android corta a rede e daria falso alarme.</summary>
  internal Func<bool> Ativo { get; set; } = () => true;

  internal event Action? Mudou;
  internal event Action<Aviso>? Avisar;

  internal Vigilante (Arquivos arq, Copia copia)
  {
    (_arq, _copia) = (arq, copia);
    Roteador = new Roteador (arq.Pasta);
    Decos = new Decos (arq.Pasta);
    _vigia = new Vigia (arq.Ler ());
    _net = new RegrasInternet (_vigia.Dados, _vigia.Registrar);
    _historico = arq.LerEventos (DateTime.Now);
    foreach (var f in _vigia.Dados.Fichas) if (f.Pistas is { } p) _pistas[f.Macs[^1]] = p;
    // Ao abrir, ninguém está "presente" até responder. Isso não registra saída nem chegada.
    if (_vigia.Dados.Fichas.Count > 0) _situacao = "retrato";
#if ANDROID || IOS
    Rede.Aprender (_vigia.Dados);
#endif
    // Os Decos respondem rápido: lê já na abertura, sem esperar o roteador.
    Task.Run (() => { LerDecos (); Mudou?.Invoke (); });
  }

  /// <summary>Alguém está conectando agora: guarda o que ele disse e verifica a rede em seguida.</summary>
  private void PediuEndereco (string mac, Pistas p)
  {
    lock (_trava) { Anotar (mac, p); _lerRoteador = true; }
    Task.Delay (4000).ContinueWith (_ => _ja.Set ());
  }

  private void Anunciou (string ip, Pistas p)
  {
    lock (_trava) if (_macDoIp.TryGetValue (ip, out var mac)) Anotar (mac, p);
  }

  /// <summary>Nomes que os aparelhos disseram ao roteador quando pediram endereço.</summary>
  internal void NomesDoRoteador (List<(string Mac, string Nome)> nomes)
  {
    lock (_trava)
    {
      foreach (var (mac, nome) in nomes)
        if (_pistas.GetValueOrDefault (mac)?.DhcpNome != nome) Anotar (mac, new Pistas { DhcpNome = nome });
      (_leuRoteador, _lerRoteador) = (DateTime.Now, false);
    }
    Mudou?.Invoke ();
  }

  internal string? EnderecoRoteador ()
  {
#if DEBUG
    if (Environment.GetEnvironmentVariable ("MINHAREDE_ROTEADOR") is { Length: > 0 } teste) return teste;
#endif
    return _situacao != "fora" && Rede.AcharPlaca () is { } p ? "https://" + p.Roteador : null;
  }

  /// <summary>Endereços dos Decos que estão respondendo; o que já funcionou vem primeiro.</summary>
  internal List<string> EnderecosDecos ()
  {
    lock (_trava)
    {
      var l = _vigia.Dados.Fichas.Where (f => f.TipoVisivel == "deco" && (f.Presente || OperatingSystem.IsAndroid ()) && IPAddress.TryParse (f.Ip, out _))
          .OrderBy (f => IPAddress.Parse (f.Ip).GetAddressBytes ()[3]).Select (f => "https://" + f.Ip).ToList ();
      if (Decos.Endereco is { } e) { l.Remove (e); l.Insert (0, e); }
      return l;
    }
  }

  internal void DosDecos (LeituraDecos r)
  {
#if ANDROID || IOS
    Rede.Aprender (r);
#endif
    Ligar (r);
    Mudou?.Invoke ();
  }

  /// <summary>Guarda na ficha de cada um onde está ligado, para continuar sabendo depois que ele sair.</summary>
  private void Ligar (LeituraDecos r)
  {
    lock (_trava)
    {
      (_ligacoes, _quandoLigacoes) = (r, DateTime.Now);
      _vigia.LeituraDosDecos ([.. r.Clientes.Keys]);
      foreach (var (mac, l) in r.Clientes)
        if (_vigia.Achar (mac) is { } f)
          f.UltimaLigacao = new (NomeDoDeco (l.DecoMac), l.Cabo, l.Banda, l.Visitas, DateTime.Now);
    }
  }

  /// <summary>Cabo ou Wi-Fi e em qual Deco: a cada 2 min (15 se deu erro), ou logo que alguém conecta, porque ele pode sair em seguida. Só lê.</summary>
  private void LerDecos ()
  {
    if (!Decos.Configurado || DateTime.Now - _tentouDecos < (Decos.Erro is { } erro ? TimeSpan.FromMinutes (erro.Contains ("não respondeu como esperado") && _falhasDecos <= 3 ? 1 : 15) : _chegouAlguem ? TimeSpan.FromSeconds (40) : TimeSpan.FromMinutes (2))) return;
    _chegouAlguem = false;
    _tentouDecos = DateTime.Now;
    if (Decos.Ler (EnderecosDecos ()) is not { } r) { _falhasDecos++; return; }
    _falhasDecos = 0;
#if ANDROID || IOS
    Rede.Aprender (r);
#endif
    Ligar (r);
  }

  /// <summary>O MAC que o Deco usa para si pode diferir no último número do que aparece na rede.</summary>
  private string? NomeDoDeco (string? mac)
  {
    if (mac is null) return null;
    var f = _vigia.Dados.Fichas.FirstOrDefault (f => f.TipoVisivel == "deco" && f.Macs.Contains (mac))
        ?? _vigia.Dados.Fichas.FirstOrDefault (f => f.TipoVisivel == "deco" && f.Macs.Any (m => Vizinho (m, mac)));
    return f?.NomeVisivel ?? _ligacoes?.Nomes.GetValueOrDefault (mac) ?? _ligacoes?.Nomes.FirstOrDefault (x => Vizinho (x.Key, mac)).Value;
  }

  private static bool Vizinho (string a, string b) =>
      a.Length == 17 && b.Length == 17 && a[..15] == b[..15] && Math.Abs (Convert.ToInt32 (a[15..], 16) - Convert.ToInt32 (b[15..], 16)) <= 3;

  private object? Liga (Ficha f)
  {
    if (_ligacoes is null || !f.Presente) return null;
    foreach (var m in f.Macs.AsEnumerable ().Reverse ())
      if (_ligacoes.Clientes.TryGetValue (m, out var l))
        return new { cabo = l.Cabo, banda = l.Banda, deco = NomeDoDeco (l.DecoMac), visitas = l.Visitas };
    return null;
  }

  private void LerRoteador ()
  {
    LerNomesRoteador ();
    LerDecos ();
    // Estado das internets direto do roteador: a cada 10 min, ou 2 min quando algo parece errado.
    var calmo = _net.Estado == "ok" && _vigia.Dados.Saidas.All (s => s.Estado == "funcionando") && _wan?.Links.All (w => w.Ligada) != false;
    if (!Roteador.Configurado || DateTime.Now - _tentouWan < TimeSpan.FromMinutes (calmo ? 10 : 2) || EnderecoRoteador () is not { } e) return;
    _tentouWan = DateTime.Now;
    if (Roteador.LerWan (e) is not { } w) return;
    if (Roteador.Bloqueados is { } bl) lock (_trava) _vigia.Dados.Cortados = [.. bl];
    lock (_trava)
    {
      foreach (var t in RegrasWan.Mudancas (_wan, w, _vigia.Dados.NomesWan, _vigia.Dados.Saidas))
      {
        _vigia.Registrar (DateTime.Now, t);
        if (_vigia.Dados.AlarmeInternet) _avisosWan.Add (new (t, $"Às {DateTime.Now:HH\\hmm}, segundo o próprio roteador."));
      }
      _wan = w;
    }
  }

  /// <summary>Só quando há novidade ou a cada 6 horas: enquanto o app lê, ninguém mais consegue entrar no roteador.</summary>
  private void LerNomesRoteador ()
  {
    if (!Roteador.Configurado || DateTime.Now - _tentouRoteador < TimeSpan.FromMinutes (Roteador.Erro is null ? 2 : 15)) return;
    if (!_lerRoteador && DateTime.Now - _leuRoteador < TimeSpan.FromHours (6)) return;
    _tentouRoteador = DateTime.Now;
    if (EnderecoRoteador () is { } e && Roteador.LerNomes (e) is { } nomes) NomesDoRoteador (nomes);
  }

  private void Anotar (string mac, Pistas p)
  {
    if (!_pistas.TryGetValue (mac, out var t)) t = _pistas[mac] = new Pistas ();
    t.Juntar (p);
    _comPistaNova.Add (mac);
  }

  internal void Iniciar ()
  {
    new Escuta (PediuEndereco, Anunciou).Iniciar ();
    Vigiar ();
    VigiarInternet ();
  }

  /// <summary>Mede a internet a cada 15 segundos, ou a cada 5 quando algo falhou.</summary>
  private void VigiarInternet () => new Thread (() =>
  {
    while (true)
    {
      try { MedirInternet (); }
      catch (Exception e) { File.AppendAllText (Path.Combine (_arq.Pasta, "erros.txt"), $"{DateTime.Now:s} {e}\r\n"); }
      Thread.Sleep (_net.Atento ? 5000 : 15000);
    }
  }) { IsBackground = true, Name = "Internet" }.Start ();

  private DateTime _gravouQueda;

  private void MedirInternet ()
  {
    string? casa;
    if (!Ativo ()) return;
    lock (_trava)
    {
      if (DateTime.Now < _valeApos) return;
      casa = _vigia.Dados.RoteadorMac;
    }
    var (estado, sondas) = Internet.Medir (casa);
#if DEBUG
    // Teste: "ok", "internet", "casa", "pausa", "ok-sem:<ip>" (o roteador para de usar a saída) ou "ok-falha:<ip>".
    if (Environment.GetEnvironmentVariable ("MINHAREDE_INTERNET") is { Length: > 0 } teste && File.ReadAllText (teste).Trim () is var x)
    {
      estado = x.Split ('-')[0];
      if (x.StartsWith ("ok-sem:")) sondas = sondas.Where (s => s.Saida != x[7..]).ToList ();
      if (x.StartsWith ("ok-falha:")) sondas = sondas.Select (s => s.Saida == x[9..] ? s with { Ok = false, Ms = null } : s).ToList ();
    }
#endif
    List<Aviso> avisos;
    bool mudou;
    lock (_trava)
    {
      if (DateTime.Now < _valeApos) return; // o PC dormiu no meio da medição
      mudou = _net.Amostra (estado, DateTime.Now, sondas);
      avisos = _net.Avisos.ToList ();
      _net.Avisos.Clear ();
      if (mudou || _net.Atual is not null && DateTime.Now - _gravouQueda > TimeSpan.FromMinutes (1))
      {
        Guardar (true);
        _gravouQueda = DateTime.Now;
      }
    }
    if (mudou) Mudou?.Invoke ();
    foreach (var a in avisos) Avisar?.Invoke (a);
  }

  private void Vigiar () => new Thread (() =>
  {
    while (true)
    {
      try { Ciclo (); }
      catch (Exception e) { File.AppendAllText (Path.Combine (_arq.Pasta, "erros.txt"), $"{DateTime.Now:s} {e}\r\n"); Falhou (); }
      _ja.WaitOne (TimeSpan.FromSeconds (60));
    }
  }) { IsBackground = true, Name = "Vigilante" }.Start ();

  internal void VerificarJa () => _ja.Set ();

  /// <summary>O PC acabou de acordar: a rede ainda está voltando, então não conclui nada por um minuto.</summary>
  internal void Acordou () { lock (_trava) _valeApos = DateTime.Now.AddSeconds (60); }

  private void Falhou ()
  {
    lock (_trava)
    {
      _verificando = false;
      if (++_falhas >= 2 && _situacao != "falhou")
      {
        if (_situacao != "procurando") _vigia.Registrar (DateTime.Now, "Perdi contato com o roteador");
        _situacao = "falhou";
        Guardar (false);
      }
    }
    Mudou?.Invoke ();
    if (_falhas < 2) _ja.Set ();
  }

  private void Ciclo ()
  {
    if (!Ativo ()) return;
    lock (_trava)
    {
      if (DateTime.Now < _valeApos) return;
      if (_observando?.Estado == "conectado") return; // não disputa a rede com o "Descobrir qual é"
      _verificando = true;
    }
    Mudou?.Invoke ();

    var placa = Rede.AcharPlaca ();
    string? roteador = null;
    for (var i = 0; placa is not null && roteador is null && i < 3; i++)
      roteador = Rede.Mac (placa, placa.Roteador);
    if (placa is null || roteador is null) { Falhou (); return; }

    lock (_trava)
    {
      _vigia.Dados.RoteadorMac ??= roteador;
      if (_vigia.Dados.RoteadorMac != roteador)
      {
        _macOutroRoteador = roteador;
        (_situacao, _verificando) = ("fora", false);
      }
    }
    if (_situacao == "fora" && _macOutroRoteador == roteador) { Mudou?.Invoke (); return; }

    var (macs, semMac) = Rede.Varrer (placa);
    var meus = Rede.MacsDestePc ();
    if (Rede.Mac (placa, placa.Roteador) is null) { Falhou (); return; } // a rede caiu no meio: não vale
    var euMac = meus.FirstOrDefault (m => _vigia.Achar (m) is not null) ?? meus.FirstOrDefault ();
    if (euMac is not null) macs[euMac] = placa.Ip.ToString ();

    bool ouvir;
    List<string> semPortas;
    lock (_trava)
    {
      if (_situacao == "falhou") _vigia.Registrar (DateTime.Now, "Voltei a verificar a rede");
      if (_vigia.Dados.Fichas.Count == 0 && _copia.Ler (roteador) is { } c) _vigia.Recuperar (c, DateTime.Now);
      if (_ligacoes is { } lig && DateTime.Now - _quandoLigacoes < TimeSpan.FromMinutes (5)) _vigia.SomarDecos (macs, [.. lig.Clientes.Keys]);
      var novos = _vigia.Presenca (macs, meus, roteador, DateTime.Now);
      _lerRoteador |= novos.Count > 0;
      // Entrou agora (novo ou de volta): lê os Decos já.
      _chegouAlguem |= _vigia.Dados.Fichas.Any (f => f.Presente && !f.DeRede && f.Sessoes.Count > 0 && DateTime.Now - f.Sessoes[^1].De < TimeSpan.FromSeconds (30));
      (_situacao, _falhas) = ("ok", 0);
      _macDoIp = macs.GroupBy (m => m.Value).ToDictionary (g => g.Key, g => g.First ().Key);
      foreach (var ip in _semMac.Keys.Except (semMac).ToList ()) _semMac.Remove (ip);
      foreach (var ip in semMac) _semMac[ip] = _semMac.GetValueOrDefault (ip) + 1;
      semPortas = macs.Where (m => !_portasVistas.Contains (m.Key) && !meus.Contains (m.Key)).Select (m => m.Value).ToList ();
      ouvir = novos.Count > 0 || DateTime.Now - _ultimaEscuta > TimeSpan.FromMinutes (10);
    }
    Mudou?.Invoke ();

    if (ouvir)
    {
      var ouvido = Descoberta.Ouvir (placa, macs.Where (m => !meus.Contains (m.Key)).Select (m => m.Value).Distinct ().ToList (), semPortas);
      lock (_trava)
      {
        _ultimaEscuta = DateTime.Now;
        foreach (var (mac, ip) in macs)
        {
          var p = _pistas.TryGetValue (mac, out var t) ? t : _pistas[mac] = new Pistas ();
          if (ouvido.TryGetValue (ip, out var o)) p.Juntar (o);
          _portasVistas.Add (mac);
          _vigia.Identificar (mac, Identificacao.Adivinhar (mac, p, mac == roteador, meus.Contains (mac)));
        }
      }
    }
    LerRoteador ();
    List<Aviso> avisos;
    string? copia;
    int quantos;
    lock (_trava)
    {
      foreach (var mac in _comPistaNova.Where (macs.ContainsKey).ToList ())
      {
        _vigia.Identificar (mac, Identificacao.Adivinhar (mac, _pistas[mac], mac == roteador, meus.Contains (mac)));
        _comPistaNova.Remove (mac);
      }
      foreach (var mac in macs.Keys)
        if (_pistas.TryGetValue (mac, out var t) && _vigia.Achar (mac) is { } f && f.Macs[^1] == mac) f.Pistas = t;
      avisos = _vigia.Avisos (DateTime.Now);
      avisos.AddRange (_avisosWan);
      _avisosWan.Clear ();
      _verificando = false;
      Guardar (true);
      (copia, quantos) = (Copia.Texto (_vigia.Dados), _vigia.Dados.Fichas.Count (f => f.Estado != Estado.Novo));
    }
    if (copia is not null && quantos > 0) _copia.Guardar (roteador, copia, quantos, DateTime.Now);
    Mudou?.Invoke ();
    Verificou?.Invoke ();
    foreach (var a in avisos) Avisar?.Invoke (a);
  }

  private void Guardar (bool dados)
  {
    if (dados) _arq.Gravar (_vigia.Dados);
    if (_vigia.Eventos.Count == 0) return;
    _arq.Anotar (_vigia.Eventos);
    _historico = _vigia.Eventos.AsEnumerable ().Reverse ().Concat (_historico).Take (300).ToList ();
    _vigia.Eventos.Clear ();
  }

  // ---------- Pedidos da tela ----------
  internal void Mexer (string id, Action<Ficha> faz)
  {
    lock (_trava)
      if (_vigia.Dados.Fichas.Find (f => f.Id == id) is { } f)
      {
        faz (f);
        f.Editado = DateTime.Now;
        Guardar (true);
      }
    Mudou?.Invoke ();
    Editou?.Invoke ();
  }

  /// <summary>Pedidos de corte em andamento ("cortando", "liberando") ou o motivo de não ter dado ("!…").</summary>
  private readonly Dictionary<string, string> _cortes = [];

  /// <summary>Corta ou libera a internet de um aparelho, no roteador. Nunca este PC, o roteador ou os Decos.</summary>
  internal void Cortar (string mac, bool cortar)
  {
    string id, nome;
    List<string> macs;
    lock (_trava)
    {
      if (_vigia.Achar (mac) is not { } f || _cortes.GetValueOrDefault (f.Id) is "cortando" or "liberando") return;
      (id, nome, macs) = (f.Id, f.NomeVisivel, f.Macs.ToList ());
      if (cortar && (f.DeRede || macs.Contains (_vigia.Dados.RoteadorMac ?? "") || f.Palpite?.Acho == "este computador" || macs.Intersect (Rede.MacsDestePc ()).Any ()))
        _cortes[id] = "!Este não dá para cortar: é o PC que controla o bloqueio ou um equipamento da rede.";
      else _cortes[id] = cortar ? "cortando" : "liberando";
      if (_cortes[id][0] == '!') id = "";
    }
    Mudou?.Invoke ();
    if (id == "") return;
    Task.Run (() =>
    {
      string? erro = null;
      try { Roteador.Cortar (EnderecoRoteador () ?? throw new ErroRoteador ("Não estou na rede de casa."), macs, cortar); }
      catch (ErroRoteador e) { erro = e.Message; }
      catch (Exception e) { erro = "Não consegui falar com o roteador: " + e.Message; }
      lock (_trava)
      {
        if (Roteador.Bloqueados is { } bl) _vigia.Dados.Cortados = [.. bl];
        if (erro is null) { _cortes.Remove (id); _vigia.Registrar (DateTime.Now, $"Internet de {nome} {(cortar ? "cortada" : "liberada")} por você"); }
        else _cortes[id] = "!" + erro;
        Guardar (true);
      }
      Mudou?.Invoke ();
    });
  }

  /// <summary>Você mudou algum cadastro: hora de contar ao outro aparelho (PC ou celular).</summary>
  internal event Action? Editou;

  /// <summary>Uma volta pela rede terminou.</summary>
  internal event Action? Verificou;

  // ---------- Sincronia com o outro aparelho ----------
  /// <summary>Fatos anotados aqui depois de certo momento, do mais velho para o mais novo.</summary>
  internal List<Evento> EventosDesde (DateTime de)
  {
    lock (_trava) return _historico.Where (e => e.Hora > de).OrderBy (e => e.Hora).ToList ();
  }

  /// <summary>Junta fatos vistos pelo outro aparelho: o mesmo texto com até 3 minutos de diferença é o mesmo fato.</summary>
  internal int JuntarEventos (List<Evento> outros)
  {
    List<Evento> novos;
    lock (_trava)
    {
      novos = outros.Where (o => !_historico.Any (e => e.Texto == o.Texto && Math.Abs ((e.Hora - o.Hora).TotalMinutes) <= 3)).ToList ();
      if (novos.Count == 0) return 0;
      _arq.Anotar (novos);
      _historico = _historico.Concat (novos).OrderByDescending (e => e.Hora).Take (300).ToList ();
    }
    Mudou?.Invoke ();
    return novos.Count;
  }

  /// <summary>Onde o PC pode estar: computadores conectados agora.</summary>
  internal List<string> IpsDeComputadores ()
  {
    lock (_trava)
      return _vigia.Dados.Fichas.Where (f => f.Presente && f.TipoVisivel == "notebook" && f.Palpite?.Acho != "este computador" && f.Ip.Length > 0)
          .OrderByDescending (f => f.Ultima).Select (f => f.Ip).ToList ();
  }

  internal List<Cadastro> Cadastros ()
  {
    lock (_trava)
      return _vigia.Dados.Fichas.Where (f => f.Estado != Estado.Novo || f.Editado is not null)
          .Select (f => new Cadastro (f.Macs.ToList (), f.Nome, f.Tipo, f.Dono, f.Comodo, f.Estado, f.AlarmeEntrar, f.AlarmeSair, f.ContaPessoa, f.Editado, f.Primeira, f.Id)).ToList ();
  }

  /// <summary>Celular: guarda o último Deco que o PC viu de cada aparelho, para saber também quando estiver sem o PC.</summary>
  internal void AprenderLigacoes (System.Text.Json.JsonElement tela)
  {
    if (!tela.TryGetProperty ("fichas", out var fs)) return;
    var n = 0;
    lock (_trava)
    {
      foreach (var x in fs.EnumerateArray ())
        if (x.TryGetProperty ("ligou", out var l) && l.ValueKind == System.Text.Json.JsonValueKind.Object && x.TryGetProperty ("macs", out var ms)
            && System.Text.Json.JsonSerializer.Deserialize<UltimaLigacao> (l, new System.Text.Json.JsonSerializerOptions (System.Text.Json.JsonSerializerDefaults.Web)) is { } u
            && ms.EnumerateArray ().Select (m => _vigia.Achar (m.GetString () ?? "")).FirstOrDefault (f => f is not null) is { } f
            && (f.UltimaLigacao is null || f.UltimaLigacao.Quando < u.Quando))
        {
          f.UltimaLigacao = u;
          n++;
        }
      if (n > 0) Guardar (true);
    }
  }

  /// <summary>Fica com o cadastro mais novo de cada aparelho. Devolve quantos mudaram aqui.</summary>
  internal int Aplicar (List<Cadastro> outros, bool adotarIds = false)
  {
    var n = 0;
    lock (_trava)
    {
      foreach (var c in outros)
      {
        var f = _vigia.Dados.Fichas.FirstOrDefault (f => f.Macs.Intersect (c.Macs).Any ());
        // O celular usa os mesmos números de ficha do PC: assim o que você toca na tela do PC acha a ficha certa aqui.
        if (adotarIds && c.Id is not null && f is not null && f.Id != c.Id && _vigia.Dados.Fichas.All (x => x.Id != c.Id)) f.Id = c.Id;
        if (f is null)
        {
          if (c.Editado is null && !adotarIds) continue;
          f = new Ficha { Id = c.Id ?? Guid.NewGuid ().ToString ("N")[..10], Macs = c.Macs.ToList (), Primeira = c.Primeira, Ultima = c.Primeira };
          _vigia.Dados.Fichas.Add (f);
        }
        else if ((c.Editado ?? DateTime.MinValue) <= (f.Editado ?? DateTime.MinValue)) continue;
        (f.Nome, f.Tipo, f.Dono, f.Comodo, f.Estado, f.AlarmeEntrar, f.AlarmeSair, f.ContaPessoa, f.Editado) =
            (c.Nome, c.Tipo, c.Dono, c.Comodo, c.Estado, c.Entrar, c.Sair, c.Conta, c.Editado);
        foreach (var m in c.Macs.Where (m => !f.Macs.Contains (m))) f.Macs.Insert (0, m);
        n++;
      }
      if (n > 0) Guardar (true);
    }
    if (n > 0) Mudou?.Invoke ();
    return n;
  }

  internal void AlarmeNovo (bool v)
  {
    lock (_trava) { _vigia.Dados.AlarmeNovo = v; Guardar (true); }
    Mudou?.Invoke ();
  }

  internal void AlarmeInternet (bool v)
  {
    lock (_trava) { _vigia.Dados.AlarmeInternet = v; Guardar (true); }
    Mudou?.Invoke ();
  }

  internal void NomearWan (string id, string? nome)
  {
    lock (_trava)
    {
      if (string.IsNullOrWhiteSpace (nome)) _vigia.Dados.NomesWan.Remove (id);
      else _vigia.Dados.NomesWan[id] = nome.Trim ();
      Guardar (true);
    }
    Mudou?.Invoke ();
  }

  internal void NomearSaida (string ip, string? nome)
  {
    lock (_trava)
      if (_vigia.Dados.Saidas.Find (s => s.Ip == ip) is { } s)
      {
        s.Nome = nome;
        Guardar (true);
      }
    Mudou?.Invoke ();
  }

  internal void Juntar (string id, string com)
  {
    lock (_trava) { _vigia.Juntar (id, com); Guardar (true); }
    Mudou?.Invoke ();
  }

  internal void TroqueiDeRoteador ()
  {
    lock (_trava)
    {
      if (_macOutroRoteador is null) return;
      _vigia.Dados.RoteadorMac = _macOutroRoteador;
      _macOutroRoteador = null;
      _situacao = "retrato";
      Guardar (true);
    }
    _ja.Set ();
  }

  /// <summary>"Descobrir qual é": pergunta por um aparelho só, a cada 3 segundos.</summary>
  internal void Observar (string? id)
  {
    var vez = Interlocked.Increment (ref _vezObservar);
    lock (_trava) _observando = id is null ? null : (id, "conectado");
    Mudou?.Invoke ();
    if (id is null) return;
    new Thread (() =>
    {
      var faltas = 0;
      var estado = "conectado";
      var fim = DateTime.Now.AddMinutes (15);
      while (vez == Volatile.Read (ref _vezObservar) && DateTime.Now < fim)
      {
        string ip;
        List<string> macs;
        lock (_trava)
        {
          if (_vigia.Dados.Fichas.Find (f => f.Id == id) is not { } f) return;
          (ip, macs) = (f.Ip, f.Macs.ToList ());
        }
        var placa = Rede.AcharPlaca ();
        if (placa is not null && Rede.Mac (placa, placa.Roteador) is not null && IPAddress.TryParse (ip, out var end))
        {
          var mac = Rede.Mac (placa, end);
          faltas = mac is not null && macs.Contains (mac) || mac is null && Rede.Ping (end) ? 0 : faltas + 1;
          var agora = faltas >= 4 ? "sumiu" : faltas == 0 && estado == "sumiu" ? "voltou" : estado;
          if (agora != estado && vez == Volatile.Read (ref _vezObservar))
          {
            estado = agora;
            lock (_trava) _observando = (id, estado);
            Mudou?.Invoke ();
          }
        }
        Thread.Sleep (faltas > 0 ? 1000 : 3000);
      }
      lock (_trava) if (vez == _vezObservar) _observando = null;
    }) { IsBackground = true }.Start ();
  }

  // ---------- O que a tela mostra ----------
  internal object Retrato (bool inicio, bool escondido)
  {
    lock (_trava)
    {
      var fs = _vigia.Dados.Fichas;
      var hoje = DateTime.Now;
      // Nomes iguais que você ainda não mudou ganham número: Echo 1, Echo 2.
      var numero = new Dictionary<string, string> ();
      foreach (var g in fs.Where (f => f.Nome is null).GroupBy (f => f.NomeVisivel).Where (g => g.Count () > 1))
        foreach (var (f, i) in g.Select ((f, i) => (f, i)))
          numero[f.Id] = $"{g.Key} {i + 1}";
      return new
      {
        situacao = _situacao, verificando = _verificando, inicio, escondido, ultima = _vigia.Dados.UltimaBoa, roteador = new { tem = Roteador.Configurado, quando = Roteador.Quando, quantos = Roteador.Quantos, erro = Roteador.Erro }, decos = new { tem = Decos.Configurado, quando = Decos.Quando, erro = Decos.Erro, quantos = _ligacoes?.Clientes.Count ?? 0 }, alarmeNovo = _vigia.Dados.AlarmeNovo, vigias = _vigia.Dados.Vigias.Where (s => s.Ate > hoje.Date.AddDays (-6)),
        semId = _semMac.Count (x => x.Value >= 3),
        observando = _observando is { } o ? new { id = o.Id, estado = o.Estado } : null,
        internet = new { estado = _net.Estado, roteadorErro = Roteador.ErroWan,
          roteador = _wan is null ? null : new { quando = Roteador.QuandoWan, divide = _wan.Divide, links = _wan.Links.Select (w => new { id = w.Interface, rotulo = w.Rotulo, nome = RegrasWan.Nome (w, _vigia.Dados.NomesWan, _vigia.Dados.Saidas, _wan.Links), meu = _vigia.Dados.NomesWan.ContainsKey (w.Interface), auto = RegrasWan.Operadora (w, _vigia.Dados.Saidas, _wan.Links) is not null, ip = w.Ip, gw = w.Gateway, ligada = w.Ligada, usada = _wan.Usa.Contains (w.Interface) }) }, alarme = _vigia.Dados.AlarmeInternet, quedas = _vigia.Dados.Quedas.AsEnumerable ().Reverse ().Take (300),
          vigias = _vigia.Dados.VigiasInternet.Where (s => s.Ate > hoje.Date.AddDays (-6)),
          saidas = _vigia.Dados.Saidas.Select (s => (s, u: _net.Uso (s))).Select (x => new
          {
            ip = x.s.Ip, nome = RegrasInternet.NomeDe (x.s, _vigia.Dados.Saidas), meu = x.s.Nome is not null || _wan?.Links.Any (w => RegrasWan.Operadora (w, _vigia.Dados.Saidas, _wan.Links) == RegrasInternet.NomeDe (x.s, _vigia.Dados.Saidas)) == true, estado = x.s.Estado, parte = x.u.Parte, ms = x.u.Ms,
            ultimaOk = x.s.UltimaOk, quedas = x.s.Quedas.AsEnumerable ().Reverse ().Take (100)
          }) },
        pessoas = _vigia.Pessoas (), copia = new { quando = _copia.Quando, quantos = _copia.Quantos, erro = _copia.Erro },
        eventos = _historico.Select (e => new { hora = e.Hora, texto = e.Texto }),
        fichas = fs.Select (f => new
        {
          id = f.Id, n = f.Nome ?? numero.GetValueOrDefault (f.Id) ?? f.NomeVisivel, t = f.TipoVisivel, st = f.Estado.ToString (), on = _vigia.Dados.Online (f),
          eu = f.Palpite?.Acho == "este computador", s = f.Palpite?.Sub, acho = f.Palpite?.Acho, pq = f.Palpite?.Porque, c = f.Palpite?.Certeza ?? 0,
          dono = f.Dono, comodo = f.Comodo, prim = f.Primeira, ult = f.Ultima, ip = f.Ip, macs = f.Macs,
          fab = Identificacao.Fabricante (f.Macs[0]) ?? (Identificacao.Privado (f.Macs[0]) ? "endereço privado" : "desconhecido"), mesmo = f.MesmoQue,
          cortado = f.Macs.Any (_vigia.Dados.Cortados.Contains), corte = _cortes.GetValueOrDefault (f.Id), pc = f.Palpite?.Acho == "este computador",
          conta = f.Conta, entrar = f.AlarmeEntrar, sair = f.AlarmeSair, sessoes = f.Sessoes.Where (s => s.Ate > hoje.Date.AddDays (-6)),
          det = Identificacao.Detalhes (f), liga = Liga (f), ligou = f.UltimaLigacao is { } ul ? new { cabo = ul.Cabo, banda = ul.Banda, deco = ul.Deco, visitas = ul.Visitas, quando = ul.Quando } : null, pistas = Identificacao.Explicar (f.Macs[^1], _pistas.GetValueOrDefault (f.Macs[^1]))
        })
      };
    }
  }

  internal string Resumo ()
  {
    lock (_trava)
    {
      var on = _vigia.Dados.Fichas.Where (f => _vigia.Dados.Online (f) && !f.DeRede).ToList ();
      return _situacao switch
      {
        "falhou" => "Não consegui verificar a rede",
        "fora" => "Fora da rede de casa, vigilância pausada",
        "procurando" => "Procurando aparelhos…",
        _ => on.Any (f => f.Estado == Estado.NaoConheco) ? "Há um aparelho não reconhecido" : _net.Estado == "internet" ? "A internet caiu" :
            _net.Estado == "ok" && _vigia.Dados.Saidas.Count > 1 && _vigia.Dados.Saidas.Where (s => s.Estado == "funcionando").ToList () is [var so] ? $"Só a {RegrasInternet.NomeDe (so, _vigia.Dados.Saidas)} está funcionando" : $"{on.Count} aparelhos conectados"
      };
    }
  }

  internal bool Alerta () { lock (_trava) return _vigia.Dados.Fichas.Any (f => f.Presente && f.Estado == Estado.NaoConheco); }
}
