using System.Buffers.Binary;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml;

namespace MinhaRede;

/// <summary>O que um aparelho contou sobre si. São textos de terceiros: nunca são tratados como comando ou HTML.</summary>
[System.Text.Json.Serialization.JsonObjectCreationHandling (System.Text.Json.Serialization.JsonObjectCreationHandling.Populate)]
internal sealed class Pistas
{
  public HashSet<string> Servicos { get; } = [];
  /// <summary>Serviços que o aparelho procurou nos outros. Só iPhone, iPad e Mac procuram os da Apple.</summary>
  public HashSet<string> Busca { get; } = [];
  /// <summary>Serviço → nome com que o aparelho se apresenta nele.</summary>
  public Dictionary<string, string> Nomes { get; } = [];
  public Dictionary<string, string> Dados { get; } = new (StringComparer.OrdinalIgnoreCase);
  public HashSet<int> Portas { get; } = [];
  [System.Text.Json.Serialization.JsonInclude]
  public string? NomeRede, NomeWindows, UpnpNome, UpnpMarca, UpnpModelo, UpnpId, DhcpNome, DhcpClasse, DhcpLista;
  [System.Text.Json.Serialization.JsonInclude]
  public bool Deco;

  public void Juntar (Pistas o)
  {
    Servicos.UnionWith (o.Servicos);
    if (Busca.Count < 100) Busca.UnionWith (o.Busca);
    Portas.UnionWith (o.Portas);
    foreach (var (k, v) in o.Nomes) Nomes[k] = v;
    foreach (var (k, v) in o.Dados) Dados[k] = v;
    NomeRede = o.NomeRede ?? NomeRede;
    NomeWindows = o.NomeWindows ?? NomeWindows;
    UpnpNome = o.UpnpNome ?? UpnpNome;
    UpnpMarca = o.UpnpMarca ?? UpnpMarca;
    UpnpModelo = o.UpnpModelo ?? UpnpModelo;
    UpnpId = o.UpnpId ?? UpnpId;
    DhcpNome = o.DhcpNome ?? DhcpNome;
    DhcpClasse = o.DhcpClasse ?? DhcpClasse;
    DhcpLista = o.DhcpLista ?? DhcpLista;
    Deco |= o.Deco;
  }
}

/// <summary>Escuta o que os aparelhos anunciam (mDNS, UPnP, nome do Windows) e testa poucas portas comuns.</summary>
internal static class Descoberta
{
  private static readonly string[] Procurados = ("_services._dns-sd._udp _googlecast._tcp _airplay._tcp _raop._tcp _apple-mobdev2._tcp _companion-link._tcp "
      + "_device-info._tcp _homekit._tcp _hap._tcp _ipp._tcp _printer._tcp _pdl-datastream._tcp _workstation._tcp _smb._tcp _spotify-connect._tcp "
      + "_androidtvremote2._tcp _amzn-wplay._tcp _matter._tcp _hue._tcp _sonos._tcp _esphomelib._tcp _miio._udp _adb-tls-connect._tcp _rdlink._tcp "
      + "_samsungmsf._tcp _FC9F5ED42C8A._tcp _dosvc._tcp").Split (' ');

  private static readonly int[] Portas = [443, 445, 515, 554, 5555, 6668, 7000, 8001, 8008, 8009, 9100, 55443, 62078];

  internal static Dictionary<string, Pistas> Ouvir (Placa p, ICollection<string> ips, ICollection<string> novos)
  {
    var r = ips.ToDictionary (i => i, _ => new Pistas ());
    var mdns = Task.Factory.StartNew (() => Mdns (p, r), TaskCreationOptions.LongRunning);
    var upnp = Task.Factory.StartNew (() => Upnp (p, r), TaskCreationOptions.LongRunning);
    Rede.EmParalelo (ips, 20, ip => { var n = NomeWindows (p, ip); lock (r[ip]) r[ip].NomeWindows = n; });
    Rede.EmParalelo (novos.SelectMany (ip => Portas.Select (porta => (ip, porta))), 40, x =>
    {
      using var s = new Socket (AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
      if (s.ConnectAsync (IPAddress.Parse (x.ip), x.porta).Wait (1200) && s.Connected)
        lock (r[x.ip]) r[x.ip].Portas.Add (x.porta);
    });
    Rede.EmParalelo (novos.Where (ip => r[ip].Portas.Contains (443)), 10, ip => { var d = EhDeco (ip); lock (r[ip]) r[ip].Deco = d; });
    try { Task.WaitAll (mdns, upnp); } catch (AggregateException) { /* sem anúncios nesta rodada */ }
    return r;
  }

  /// <summary>O certificado da página do Deco traz "tplinkdeco.net". Só lê o certificado, não abre a página.</summary>
  private static bool EhDeco (string ip)
  {
    var achou = false;
    using var c = new TcpClient ();
    if (!c.ConnectAsync (ip, 443).Wait (2000)) return false;
    c.ReceiveTimeout = c.SendTimeout = 3000;
    try
    {
      using var s = new SslStream (c.GetStream (), false, (_, cert, _, _) =>
      {
        achou = cert is X509Certificate2 x
            && (x.Subject + string.Join (" ", x.Extensions.Select (e => e.Format (false)))).Contains ("tplinkdeco", StringComparison.OrdinalIgnoreCase);
        return true;
      });
      s.AuthenticateAsClient ("tplinkdeco.net");
    }
    catch (Exception e) when (e is IOException or System.Security.Authentication.AuthenticationException) { /* o certificado já foi visto */ }
    return achou;
  }

  // ---------- Nome do Windows (NetBIOS) ----------
  private static string? NomeWindows (Placa p, string ip)
  {
    using var s = new Socket (AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 1500 };
    s.Bind (new IPEndPoint (p.Ip, 0));
    var q = new List<byte> { 0x12, 0x34, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0x20, (byte)'C', (byte)'K' };
    q.AddRange (Enumerable.Repeat ((byte)'A', 30));
    q.AddRange (new byte[] { 0, 0, 0x21, 0, 1 });
    s.SendTo (q.ToArray (), new IPEndPoint (IPAddress.Parse (ip), 137));
    var b = new byte[2000];
    int n;
    try { n = s.Receive (b); } catch (SocketException) { return null; }
    for (var i = 0; n > 56 && i < b[56] && 57 + 18 * i + 18 <= n; i++)
      if (b[72 + 18 * i] == 0 && (b[73 + 18 * i] & 0x80) == 0) // nome da máquina, não do grupo
        return Limpo (Encoding.Latin1.GetString (b, 57 + 18 * i, 15));
    return null;
  }

  internal static string? Limpo (string? t)
  {
    t = t is null ? null : string.Concat (t.Where (c => !char.IsControl (c))).Trim ();
    return string.IsNullOrEmpty (t) ? null : t.Length > 60 ? t[..60] : t;
  }

  // ---------- UPnP ----------
  private static void Upnp (Placa p, Dictionary<string, Pistas> r)
  {
    var locais = new HashSet<(string, string)> ();
    using (var s = new Socket (AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 400 })
    {
      s.Bind (new IPEndPoint (p.Ip, 0));
      s.SetSocketOption (SocketOptionLevel.IP, SocketOptionName.MulticastInterface, p.Ip.GetAddressBytes ());
      var b = new byte[4096];
      var ini = Environment.TickCount64;
      var envios = 0;
      while (Environment.TickCount64 - ini < 5000)
      {
        if (envios < 2 && Environment.TickCount64 - ini >= envios * 2000)
        {
          envios++;
          foreach (var st in new[] { "upnp:rootdevice", "urn:dial-multiscreen-org:service:dial:1" })
            s.SendTo (Encoding.ASCII.GetBytes ($"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: {st}\r\n\r\n"),
                new IPEndPoint (IPAddress.Parse ("239.255.255.250"), 1900));
        }
        EndPoint de = new IPEndPoint (IPAddress.Any, 0);
        int n;
        try { n = s.ReceiveFrom (b, ref de); } catch (SocketException) { continue; }
        var ip = ((IPEndPoint)de).Address.ToString ();
        if (!r.ContainsKey (ip)) continue;
        foreach (var l in Encoding.Latin1.GetString (b, 0, n).Split ("\r\n"))
          if (l.StartsWith ("location:", StringComparison.OrdinalIgnoreCase) && locais.Count < 80)
            locais.Add ((ip, l[9..].Trim ()));
      }
    }
    using var h = new HttpClient (new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false })
        { Timeout = TimeSpan.FromSeconds (4), MaxResponseContentBufferSize = 100_000 };
    foreach (var (ip, url) in locais)
      try
      {
        // Só busca no próprio aparelho que respondeu.
        if (!Uri.TryCreate (url, UriKind.Absolute, out var u) || u.Scheme != "http" || u.Host != ip) continue;
        var x = new XmlDocument { XmlResolver = null };
        using (var leitor = XmlReader.Create (new StringReader (h.GetStringAsync (u).Result),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
          x.Load (leitor);
        string? Pega (string nome) => Limpo (x.SelectSingleNode ($"//*[local-name()='device']/*[local-name()='{nome}']")?.InnerText);
        lock (r[ip])
        {
          var o = r[ip];
          o.UpnpNome ??= Pega ("friendlyName");
          o.UpnpMarca ??= Pega ("manufacturer");
          o.UpnpModelo ??= Pega ("modelName");
          o.UpnpId ??= Pega ("UDN");
        }
      }
      catch (Exception e) when (e is AggregateException or XmlException or InvalidOperationException) { /* descrição ruim: ignora */ }
  }

  // ---------- mDNS ----------
  private static void Mdns (Placa p, Dictionary<string, Pistas> r)
  {
    var grupo = IPAddress.Parse ("224.0.0.251");
    var socks = new List<Socket> ();
    foreach (var porta in new[] { 0, 5353 })
      try
      {
        var s = new Socket (AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 300 };
        s.SetSocketOption (SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        s.Bind (new IPEndPoint (p.Ip, porta));
        s.SetSocketOption (SocketOptionLevel.IP, SocketOptionName.MulticastInterface, p.Ip.GetAddressBytes ());
        if (porta != 0)
          s.SetSocketOption (SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption (grupo, p.Ip));
        socks.Add (s);
      }
      catch (SocketException) { /* porta em uso: a outra basta */ }

    var fim = Environment.TickCount64 + 8000;
    var outros = new HashSet<string> ();
    var ouvintes = socks.Select (s => new Thread (() =>
    {
      var b = new byte[9000];
      while (Environment.TickCount64 < fim)
      {
        EndPoint de = new IPEndPoint (IPAddress.Any, 0);
        int n;
        try { n = s.ReceiveFrom (b, ref de); } catch (SocketException) { continue; }
        var ip = ((IPEndPoint)de).Address.ToString ();
        if (!r.TryGetValue (ip, out var o)) continue;
        lock (o)
          try { Ler (b.AsSpan (0, n), o, ip, outros); } catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException) { /* pacote torto */ }
      }
    }) { IsBackground = true }).ToList ();
    ouvintes.ForEach (t => t.Start ());

    void Enviar (IEnumerable<string> nomes, IPAddress para)
    {
      foreach (var bloco in nomes.Chunk (8))
      {
        var m = new List<byte> { 0, 0, 0, 0, 0, (byte)bloco.Length, 0, 0, 0, 0, 0, 0 };
        foreach (var nome in bloco)
        {
          foreach (var parte in nome.Split ('.'))
          {
            var t = Encoding.UTF8.GetBytes (parte);
            m.Add ((byte)Math.Min (63, t.Length));
            m.AddRange (t.Take (63));
          }
          m.AddRange (new byte[] { 0, 0, 12, 0x80, 1 });
        }
        foreach (var s in socks)
          try { s.SendTo (m.ToArray (), new IPEndPoint (para, 5353)); } catch (SocketException) { /* segue */ }
      }
    }
    var servicos = Procurados.Select (s => s + ".local").ToList ();
    Enviar (servicos, grupo);
    foreach (var ip in r.Keys)
      Enviar ([string.Join ('.', ip.Split ('.').Reverse ()) + ".in-addr.arpa", "_services._dns-sd._udp.local"], IPAddress.Parse (ip));
    Thread.Sleep (3000);
    List<string> mais;
    lock (outros) mais = outros.Except (servicos).Take (40).ToList ();
    Enviar (servicos.Concat (mais), grupo);
    ouvintes.ForEach (t => t.Join ());
    socks.ForEach (s => s.Dispose ());
  }

  internal static string Nome (ReadOnlySpan<byte> b, ref int o)
  {
    var partes = new List<string> ();
    var volta = -1;
    for (var i = 0; i < 60; i++)
    {
      int l = b[o];
      if (l == 0) { o++; break; }
      if ((l & 0xC0) == 0xC0)
      {
        if (volta < 0) volta = o + 2;
        o = ((l & 63) << 8) | b[o + 1];
        continue;
      }
      partes.Add (Encoding.UTF8.GetString (b.Slice (o + 1, l)));
      o += 1 + l;
    }
    if (volta >= 0) o = volta;
    return string.Join ('.', partes);
  }

  internal static void Ler (ReadOnlySpan<byte> b, Pistas p, string ip, HashSet<string> outros)
  {
    int Curto (ReadOnlySpan<byte> x, int i) => BinaryPrimitives.ReadUInt16BigEndian (x[i..]);
    int perguntas = Curto (b, 4), respostas = Curto (b, 6) + Curto (b, 8) + Curto (b, 10), o = 12;
    for (var i = 0; i < perguntas; i++)
    {
      var q = Nome (b, ref o);
      if ((b[2] & 0x80) == 0 && p.Busca.Count < 60) p.Busca.Add (q.Replace (".local", ""));
      o += 4;
    }
    if ((b[2] & 0x80) == 0) return; // era pergunta, não resposta
    var reverso = string.Join ('.', ip.Split ('.').Reverse ()) + ".in-addr.arpa";
    for (var i = 0; i < respostas; i++)
    {
      var nome = Nome (b, ref o);
      int tipo = Curto (b, o), tam = Curto (b, o + 8);
      o += 10;
      if (tipo == 12)
      {
        var q = o;
        var alvo = Nome (b, ref q);
        if (nome.StartsWith ("_services._dns-sd"))
        {
          p.Servicos.Add (alvo.Replace (".local", ""));
          lock (outros) outros.Add (alvo);
        }
        else if (nome == reverso) p.NomeRede = Limpo (alvo.Replace (".local", ""));
        else if (nome.StartsWith ('_') && !nome.Contains ("._sub."))
        {
          var s = nome.Replace (".local", "");
          p.Servicos.Add (s);
          var fim = alvo.IndexOf ("." + s, StringComparison.OrdinalIgnoreCase);
          if (fim > 0 && Limpo (alvo[..fim]) is { } n) p.Nomes[s] = n;
        }
      }
      else if (tipo == 16)
        for (var j = o; j < o + tam && b[j] > 0; j += 1 + b[j])
        {
          var par = Encoding.UTF8.GetString (b.Slice (j + 1, b[j])).Split ('=', 2);
          // "cast.md", "airplay.model": o serviço separa campos de nome igual.
          var serv = nome.Contains ("_googlecast.") ? "cast" : nome.Contains ("_airplay.") ? "airplay" : nome.Contains ("_amzn-wplay.") ? "amzn"
              : nome.Contains ("_adb-tls-connect.") ? "adb" : nome.Contains ("_device-info.") ? "info" : nome.Contains ("_ipp") ? "ipp" : null;
          if (serv is not null && par.Length == 2 && Limpo (par[1]) is { } v) p.Dados[serv + "." + par[0]] = v;
        }
      o += tam;
    }
  }
}
