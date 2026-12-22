using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;

namespace MinhaRede;

/// <summary>O que você cadastrou num aparelho, para levar ao outro. Sem horários de ninguém.</summary>
internal sealed record Cadastro (List<string> Macs, string? Nome, string? Tipo, string? Dono, string? Comodo, Estado Estado,
    bool Entrar, bool Sair, bool? Conta, DateTime? Editado, DateTime Primeira, string? Id = null);

/// <summary>Uma conversa: os cadastros, os fatos que o celular viu sozinho e, na volta, a tela do PC.</summary>
internal sealed record Pacote (List<Cadastro> Cadastros, List<Evento>? Eventos = null, JsonElement? Retrato = null, List<AvisoDado>? Avisos = null, List<string>? Longe = null, List<Comando>? Comandos = null);

/// <summary>Pedido do celular para o PC cortar ou liberar a internet de um aparelho. Hora e número impedem que alguém repita um pedido antigo.</summary>
internal sealed record Comando (string Numero, DateTime Hora, string Mac, bool Cortar);

/// <summary>Um aviso que o PC deu (aparelho novo, alarme de entrar/sair, internet): o celular avisa também.</summary>
internal sealed record AvisoDado (DateTime Hora, string Titulo, string Texto);

/// <summary>
///     PC e celular trocam os cadastros direto pelo Wi-Fi de casa, sem nuvem: o PC escuta na porta 47800 e o celular
///     chama. Tudo vai cifrado com uma chave que só os dois têm (sync.key); quem não tem a chave não lê nem muda nada.
/// </summary>
internal sealed class Sincronia (string pasta, Vigilante v)
{
  internal const int Porta = 47800;
  private static readonly JsonSerializerOptions Op = new () { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
  private string Chave => Path.Combine (pasta, "sync.key");
  internal bool Pronta => File.Exists (Chave);
  internal DateTime? Quando { get; private set; }
  internal string? Erro { get; private set; }

  private byte[] Segredo () => Convert.FromBase64String (File.ReadAllText (Chave).Trim ());

  // AES-CBC + HMAC-SHA256 (cifra e depois assina): funciona igual no Windows e no Android.
  internal static byte[] Fechar (byte[] segredo, byte[] claro)
  {
    using var aes = Aes.Create ();
    aes.Key = segredo[..32];
    aes.GenerateIV ();
    var c = aes.EncryptCbc (claro, aes.IV);
    byte[] corpo = [.. aes.IV, .. c];
    return [.. HMACSHA256.HashData (segredo[32..], corpo), .. corpo];
  }

  internal static byte[]? Abrir (byte[] segredo, byte[] dados)
  {
    if (dados.Length < 32 + 16 + 16) return null;
    var corpo = dados[32..];
    if (!CryptographicOperations.FixedTimeEquals (HMACSHA256.HashData (segredo[32..], corpo), dados[..32])) return null;
    using var aes = Aes.Create ();
    aes.Key = segredo[..32];
    return aes.DecryptCbc (corpo[16..], corpo[..16]);
  }

  private static void Escrever (Stream s, byte[] b)
  {
    s.Write (BitConverter.GetBytes (b.Length));
    s.Write (b);
  }

  private static byte[] Ler (Stream s)
  {
    var n = new byte[4];
    s.ReadExactly (n);
    var t = BitConverter.ToInt32 (n);
    if (t is < 0 or > 4_000_000) throw new IOException ("tamanho estranho");
    var b = new byte[t];
    s.ReadExactly (b);
    return b;
  }

  /// <summary>PC: atende o celular. Cada conversa: recebe os cadastros dele, aplica os mais novos, devolve os daqui.</summary>
  private readonly List<AvisoDado> _avisos = [];
  private readonly HashSet<string> _feitos = [];
  private readonly List<Comando> _pedidos = [];

  /// <summary>Celular: deixa o pedido na fila; vai na próxima conversa com o PC. Depois de 90 segundos sem conseguir, desiste.</summary>
  internal void Pedir (string mac, bool cortar)
  {
    lock (_pedidos) { _pedidos.RemoveAll (c => c.Mac == mac); _pedidos.Add (new (Guid.NewGuid ().ToString ("N"), DateTime.UtcNow, mac, cortar)); }
  }

  /// <summary>Endereço do Tailscale (100.64.0.0/10): por ele o celular acha o PC fora de casa.</summary>
  internal static bool DeLonge (string ip) => IPAddress.TryParse (ip, out var a) && a.GetAddressBytes () is [100, var b, ..] && b is >= 64 and < 128;

  private static List<string> MeusDeLonge () => System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces ()
      .Where (n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
      .SelectMany (n => n.GetIPProperties ().UnicastAddresses).Select (u => u.Address)
      .Where (a => a.AddressFamily == AddressFamily.InterNetwork).Select (a => a.ToString ()).Where (DeLonge).ToList ();

  /// <summary>Celular: um aviso do PC que ainda não tinha chegado aqui.</summary>
  internal event Action<Aviso>? Chegou;

  internal void Escutar ()
  {
    v.Avisar += a => { lock (_avisos) { _avisos.Add (new (DateTime.Now, a.Titulo, a.Texto)); if (_avisos.Count > 50) _avisos.RemoveAt (0); } };
    Ouvir ();
  }

  private void Ouvir () => new Thread (() =>
  {
    while (true)
    {
      try
      {
        var l = new TcpListener (IPAddress.Any, Porta);
        l.Start ();
        while (true)
        {
          using var c = l.AcceptTcpClient ();
          c.ReceiveTimeout = c.SendTimeout = 15000;
          try { Atender (c.GetStream ()); }
          catch (Exception e) when (e is IOException or SocketException or JsonException or CryptographicException) { /* conversa cortada */ }
        }
      }
      catch (SocketException) { Thread.Sleep (60000); } // porta ocupada: tenta depois
    }
  }) { IsBackground = true, Name = "Sincronia" }.Start ();

  private void Atender (Stream s)
  {
    if (!Pronta) return;
    var k = Segredo ();
    if (Abrir (k, Ler (s)) is not { } claro) return; // sem a chave certa, nem responde
    var p = JsonSerializer.Deserialize<Pacote> (claro, Op);
    if (p is null) return;
    v.Aplicar (p.Cadastros);
    foreach (var c in p.Comandos ?? [])
      if (Math.Abs ((DateTime.UtcNow - c.Hora.ToUniversalTime ()).TotalMinutes) < 2 && _feitos.Add (c.Numero)) v.Cortar (c.Mac, c.Cortar);
    if (p.Eventos is { Count: > 0 } ev) v.JuntarEventos (ev); // o que o celular viu enquanto não achava o PC
    var tela = JsonSerializer.SerializeToElement (v.Retrato (false, false), new JsonSerializerOptions (JsonSerializerDefaults.Web));
    List<AvisoDado> avisos;
    lock (_avisos) avisos = _avisos.ToList ();
    Escrever (s, Fechar (k, JsonSerializer.SerializeToUtf8Bytes (new Pacote (v.Cadastros (), null, tela, avisos, MeusDeLonge ()), Op)));
    (Quando, Erro) = (DateTime.Now, null);
  }

  /// <summary>Celular: a última tela recebida do PC. Enquanto ela for recente, o celular mostra a mesma coisa que o PC.</summary>
  internal JsonElement? Tela { get; private set; }
  internal DateTime QuandoTela { get; private set; }
  internal bool PcPerto => Tela is not null && DateTime.Now - QuandoTela < TimeSpan.FromSeconds (150);

  /// <summary>Celular: procura o PC e troca os cadastros. Devolve se conseguiu.</summary>
  internal bool Trocar (IEnumerable<string> ondeProcurar)
  {
    if (!Pronta) return false;
    var k = Segredo ();
    var guardado = Path.Combine (pasta, "sync-pc.txt");
    var longe = Path.Combine (pasta, "sync-pc-longe.txt");
    // Primeiro o PC no Wi-Fi de casa; depois pelo Tailscale (se estiver ligado no celular); por fim, os computadores da rede.
    var ips = (File.Exists (guardado) ? [File.ReadAllText (guardado).Trim ()] : Array.Empty<string> ())
        .Concat (File.Exists (longe) ? File.ReadAllLines (longe) : []).Concat (ondeProcurar).Where (i => i.Length > 0).Distinct ();
    foreach (var ip in ips)
      try
      {
        using var c = new TcpClient ();
        if (!c.ConnectAsync (ip, Porta).Wait (DeLonge (ip) ? 5000 : 700) || !c.Connected) continue;
        c.ReceiveTimeout = c.SendTimeout = 15000;
        var s = c.GetStream ();
        var enviado = Path.Combine (pasta, "sync-eventos.txt");
        var desde = File.Exists (enviado) && DateTime.TryParse (File.ReadAllText (enviado), null, System.Globalization.DateTimeStyles.RoundtripKind, out var d) ? d : DateTime.Now.AddDays (-1);
        var meus = v.EventosDesde (desde);
        List<Comando> pedidos;
        lock (_pedidos) { _pedidos.RemoveAll (c => DateTime.UtcNow - c.Hora > TimeSpan.FromSeconds (90)); pedidos = _pedidos.ToList (); }
        Escrever (s, Fechar (k, JsonSerializer.SerializeToUtf8Bytes (new Pacote (v.Cadastros (), meus, Comandos: pedidos), Op)));
        if (Abrir (k, Ler (s)) is not { } claro || JsonSerializer.Deserialize<Pacote> (claro, Op) is not { } p) continue;
        lock (_pedidos) _pedidos.RemoveAll (pedidos.Contains);
        if (meus.Count > 0) File.WriteAllText (enviado, meus[^1].Hora.ToString ("O"));
        v.Aplicar (p.Cadastros, true);
        if (p.Retrato is { } t) { (Tela, QuandoTela) = (t, DateTime.Now); v.AprenderLigacoes (t); }
        // Avisos do PC que este celular ainda não deu. Na primeira conversa, os antigos não contam.
        var marca = Path.Combine (pasta, "sync-avisos.txt");
        var ultimo = File.Exists (marca) && DateTime.TryParse (File.ReadAllText (marca), null, System.Globalization.DateTimeStyles.RoundtripKind, out var u) ? u : DateTime.Now;
        var novos = (p.Avisos ?? []).Where (a => a.Hora > ultimo && DateTime.Now - a.Hora < TimeSpan.FromHours (6)).ToList ();
        File.WriteAllText (marca, (p.Avisos is { Count: > 0 } todos ? todos.Max (a => a.Hora) : ultimo).ToString ("O"));
        foreach (var a in novos) Chegou?.Invoke (new (a.Titulo, a.Texto));
        if (!DeLonge (ip)) File.WriteAllText (guardado, ip);
        if (p.Longe is { Count: > 0 } l) File.WriteAllLines (longe, l);
        (Quando, Erro) = (DateTime.Now, null);
        return true;
      }
      catch (Exception e) when (e is IOException or SocketException or AggregateException or JsonException or CryptographicException) { /* tenta o próximo */ }
    Erro = "Não achei o PC na rede.";
    return false;
  }
}
