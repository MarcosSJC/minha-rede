using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Android.Content;
using ConnectivityManager = Android.Net.ConnectivityManager;
using TransportType = Android.Net.TransportType;
using Inet4Address = Java.Net.Inet4Address;

namespace MinhaRede;

/// <summary>Rede Wi-Fi em que o celular está.</summary>
internal sealed record Placa (int Indice, IPAddress Ip, IPAddress Roteador, uint Inicio, uint Fim);

/// <summary>
///     O Android não deixa um app ver o MAC dos outros aparelhos. Então o celular descobre quem está na rede
///     perguntando "você está aí?" a cada endereço (ping), e sabe quem é quem pela lista dos Decos e pelo que já
///     estava cadastrado (o mesmo endereço continua sendo o mesmo aparelho até os Decos dizerem outra coisa).
/// </summary>
internal static class Rede
{
  private static readonly ConcurrentDictionary<string, string> Tabela = new ();
  private static string? _roteadorIp, _roteadorMac;
  private static LeituraDecos? _decos;
  private static DateTime _quandoDecos;

  internal static uint Num (IPAddress ip)
  {
    var b = ip.GetAddressBytes ();
    return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
  }

  internal static IPAddress Ip (uint n) => new (new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n });

  internal static string Texto (byte[] b) => string.Join ("-", b.Take (6).Select (x => x.ToString ("X2")));

  /// <summary>O que já estava cadastrado: o último endereço de cada aparelho e qual é o roteador.</summary>
  internal static void Aprender (Dados d)
  {
    foreach (var f in d.Fichas.Where (f => f.Ip is { Length: > 0 }).OrderBy (f => f.Ultima))
      Tabela.TryAdd (f.Ip, f.Macs[^1]);
    _roteadorMac = d.RoteadorMac;
    _roteadorIp = d.Fichas.FirstOrDefault (f => f.Macs.Contains (d.RoteadorMac ?? "-"))?.Ip;
    if (_roteadorIp is not null && _roteadorMac is not null) Tabela[_roteadorIp] = _roteadorMac;
  }

  /// <summary>Os Decos dizem o endereço e o MAC de cada um: isso vale mais que o cadastro antigo.</summary>
  internal static void Aprender (LeituraDecos r)
  {
    foreach (var (mac, l) in r.Clientes)
      if (l.Ip is { Length: > 0 } ip && ip != _roteadorIp) Tabela[ip] = mac;
    (_decos, _quandoDecos) = (r, DateTime.Now);
  }

  internal static Placa? AcharPlaca ()
  {
    var cm = (ConnectivityManager?)global::Android.App.Application.Context.GetSystemService (Context.ConnectivityService);
    if (cm is null) return null;
    foreach (var n in new[] { cm.ActiveNetwork }.Concat (cm.GetAllNetworks ()))
    {
      if (n is null || cm.GetNetworkCapabilities (n) is not { } c || !(c.HasTransport (TransportType.Wifi) || c.HasTransport (TransportType.Ethernet))) continue;
      if (cm.GetLinkProperties (n) is not { } lp) continue;
      var gw = lp.Routes.FirstOrDefault (r => r.IsDefaultRoute && r.Gateway is Inet4Address)?.Gateway;
      foreach (var la in lp.LinkAddresses)
        if (la.Address is Inet4Address a && gw is not null)
        {
          var ip = new IPAddress (a.GetAddress ()!.Select (x => (byte)x).ToArray ());
          var prefixo = Math.Clamp (la.PrefixLength, 24, 30);
          var mascara = uint.MaxValue << (32 - prefixo);
          var rede = Num (ip) & mascara;
          return new Placa (0, ip, new IPAddress (gw.GetAddress ()!.Select (x => (byte)x).ToArray ()), rede + 1, (rede | ~mascara) - 1);
        }
    }
    return null;
  }

  /// <summary>O MAC deste celular, segundo os Decos (o Android não diz o próprio).</summary>
  internal static HashSet<string> MacsDestePc () =>
      AcharPlaca () is { } p && Tabela.TryGetValue (p.Ip.ToString (), out var m) ? [m] : [];

  internal static string? Mac (Placa p, IPAddress ip) =>
      Tabela.TryGetValue (ip.ToString (), out var m) && Responde (ip) ? m : null;

  /// <summary>Respondeu ao ping, ou recusou uma conexão: nos dois casos o aparelho está lá.</summary>
  internal static bool Responde (IPAddress ip, int ms = 900)
  {
    if (Ping (ip, ms)) return true;
    try
    {
      using var s = new Socket (AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
      var t = s.ConnectAsync (ip, 7);
      return t.Wait (ms) || t.Exception?.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused };
    }
    catch (Exception e) when (e is AggregateException or SocketException) { return e.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused }; }
  }

  /// <summary>Ping pelo Java do próprio Android: o Ping do .NET derruba o app quando muitos rodam juntos.</summary>
  internal static bool Ping (IPAddress ip, int ms = 900)
  {
    try { return Java.Net.InetAddress.GetByAddress (ip.GetAddressBytes ())!.IsReachable (ms); }
    catch (Java.Lang.Exception) { return false; }
  }

  /// <summary>Usa o "ping" do sistema: só ele deixa o pacote morrer no segundo salto e contar por onde passou.</summary>
  internal static Sonda Sondar (IPAddress a, IPAddress roteador)
  {
    string? saida = null;
    for (var i = 0; i < 2 && saida is null; i++)
      if (System.Text.RegularExpressions.Regex.Match (Comando ("-c", "1", "-W", "2", "-t", "2", a.ToString ()), @"From (\d+\.\d+\.\d+\.\d+)") is { Success: true } m && m.Groups[1].Value != roteador.ToString ())
        saida = m.Groups[1].Value;
    var f = System.Text.RegularExpressions.Regex.Match (Comando ("-c", "1", "-W", "2", a.ToString ()), @"time=([\d.]+)");
    return new Sonda (a.ToString (), saida, f.Success, f.Success ? (int)double.Parse (f.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : null);
  }

  private static string Comando (params string[] args)
  {
    try
    {
      var p = new Java.Lang.ProcessBuilder (["/system/bin/ping", .. args]).RedirectErrorStream (true)!.Start ()!;
      using var r = new StreamReader (p.InputStream!);
      var t = r.ReadToEnd ();
      p.WaitFor ();
      return t;
    }
    catch (Exception) { return ""; }
  }

  internal static (Dictionary<string, string> Macs, List<string> SemMac) Varrer (Placa p)
  {
    var macs = new ConcurrentDictionary<string, string> ();
    var semMac = new ConcurrentBag<string> ();
    var eu = p.Ip.ToString ();
    EmParalelo (Enumerable.Range (0, (int)(p.Fim - p.Inicio + 1)).Select (i => Ip (p.Inicio + (uint)i)).Where (ip => ip.ToString () != eu), 32, ip =>
    {
      if (!Responde (ip)) return;
      if (Tabela.TryGetValue (ip.ToString (), out var mac)) macs[mac] = ip.ToString ();
      else semMac.Add (ip.ToString ());
    });
    // Celular dormindo não responde ao ping, mas o Deco sabe que ele está conectado.
    if (_decos is { } d && DateTime.Now - _quandoDecos < TimeSpan.FromMinutes (5))
      foreach (var (mac, l) in d.Clientes)
        if (l.Ip is { Length: > 0 } ip && ip != eu && !macs.ContainsKey (mac)) macs[mac] = ip;
    return (new (macs), semMac.ToList ());
  }

  internal static void EmParalelo<T> (IEnumerable<T> itens, int linhas, Action<T> faz)
  {
    var fila = new ConcurrentQueue<T> (itens);
    var ts = Enumerable.Range (0, Math.Min (linhas, fila.Count)).Select (_ => new Thread (() =>
    {
      while (fila.TryDequeue (out var x))
        try { faz (x); } catch (Exception) { /* um aparelho com resposta estranha não derruba a varredura */ }
    }) { IsBackground = true }).ToList (); // no Android, pilha pequena derruba o app
    ts.ForEach (t => t.Start ());
    ts.ForEach (t => t.Join ());
  }
}
