using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace MinhaRede;

/// <summary>Palpite sobre o que é um aparelho. Certeza: 1 baixa, 2 média, 3 alta.</summary>
internal sealed record Palpite (string Nome, string Tipo, string Sub, string Acho, string Porque, int Certeza, string? Unico = null, string? Anunciado = null);

internal static partial class Identificacao
{
  private static readonly Lazy<Dictionary<string, string>> Lista = new (() =>
  {
    using var s = typeof (Identificacao).Assembly.GetManifestResourceStream ("fabricantes.gz");
    if (s is null) return [];
    using var t = new StreamReader (new GZipStream (s, CompressionMode.Decompress));
    var d = new Dictionary<string, string> (45000);
    while (t.ReadLine () is { } l)
      if (l.Length > 7) d[l[..6]] = l[7..];
    return d;
  });

  /// <summary>Endereço sorteado pelo próprio aparelho, comum em celulares: segundo caractere 2, 6, A ou E.</summary>
  internal static bool Privado (string mac) => mac.Length > 1 && "26AE".Contains (mac[1]);

  internal static string? Fabricante (string mac)
  {
    if (Privado (mac) || !Lista.Value.TryGetValue (mac.Replace ("-", "")[..6], out var f)) return null;
    f = Sobras ().Replace (f.Split ('(')[0], "").Trim (' ', ',', '.');
    return f.Length > 3 && f == f.ToUpperInvariant () ? Bonito (f) : f;
  }

  [GeneratedRegex (@"[ ,.]+(inc|incorporated|corp|corporation|corporate|ltd|limited|llc|gmbh|co|company|technologies|technology|electronics|systems|smart|international)\b\.?", RegexOptions.IgnoreCase)]
  private static partial Regex Sobras ();

  [GeneratedRegex (@"^(android([-_ ].*)?|linux.*|spotify ?connect.*|none|localhost|unknown.*|esp[-_].*|wlan.*|[0-9a-f-]{12,}|\d+[-.]\d+.*)$", RegexOptions.IgnoreCase)]
  private static partial Regex Generico ();

  private static bool ProcuraApple (Pistas p) => p.Busca.Contains ("_companion-link._tcp") || p.Busca.Contains ("_rdlink._tcp");

  /// <summary>A lista do que o aparelho pede ao conectar varia por sistema. Esta combinação é típica de iPhone, iPad e Mac.</summary>
  private static bool PedeComoApple (string? lista) => lista is not null && lista.StartsWith ("1,121,3,6,15") && lista.Contains (",119") && lista.Contains (",252");

  /// <summary>Fabricantes de placas que vão dentro de aparelhos de outras marcas.</summary>
  private static readonly string[] SoPlaca = ["Gaoshengda", "Espressif", "AzureWave", "Murata", "Hon Hai", "Liteon", "Lite-On", "Cloud Network", "Realtek",
      "AMPAK", "FN-Link", "Tuya", "Intel", "AI-Link", "Universal Global", "Wistron", "Quectel", "Texas Instruments"];

  private static readonly Dictionary<int, string> NomePorta = new ()
  {
    [80] = "página web", [443] = "página segura", [445] = "pastas do Windows", [515] = "impressão", [554] = "câmera (vídeo)", [5555] = "controle ADB do Android",
    [6668] = "Tuya", [7000] = "AirPlay", [8001] = "TV Samsung", [8008] = "Google Cast", [8009] = "Google Cast", [9100] = "impressão", [55443] = "Amazon", [62078] = "iPhone ou iPad"
  };

  private static readonly Dictionary<string, string> NomeServico = new (StringComparer.OrdinalIgnoreCase)
  {
    ["_googlecast._tcp"] = "Google Cast", ["_airplay._tcp"] = "AirPlay", ["_spotify-connect._tcp"] = "Spotify Connect", ["_androidtvremote2._tcp"] = "controle do Google TV",
    ["_ipp._tcp"] = "impressão", ["_ipps._tcp"] = "impressão", ["_printer._tcp"] = "impressão", ["_pdl-datastream._tcp"] = "impressão", ["_scanner._tcp"] = "digitalização",
    ["_uscan._tcp"] = "digitalização", ["_uscans._tcp"] = "digitalização", ["_http._tcp"] = "página web", ["_adb._tcp"] = "ADB do Android", ["_adb-tls-connect._tcp"] = "ADB do Android",
    ["_samsungmsf._tcp"] = "TV Samsung", ["_amzn-wplay._tcp"] = "Fire TV", ["_matterd._udp"] = "Matter (casa inteligente)", ["_meshcop._udp"] = "Thread (casa inteligente)",
    ["_trel._udp"] = "Thread (casa inteligente)", ["_companion-link._tcp"] = "Continuidade da Apple", ["_FC9F5ED42C8A._tcp"] = "Quick Share", ["_dosvc._tcp"] = "atualizações do Windows",
    ["_googlezone._tcp"] = "Google Home", ["_canon-chmp._tcp"] = "Canon"
  };

  /// <summary>Tudo o que o aparelho informou, sem esconder nada: rótulo e valor.</summary>
  internal static List<string[]> Detalhes (Ficha f)
  {
    var r = new List<string[]> ();
    var p = f.Pistas ?? new Pistas ();
    void Por (string rotulo, params string?[] v)
    {
      var u = v.Where (x => !string.IsNullOrWhiteSpace (x)).Distinct (StringComparer.OrdinalIgnoreCase).ToList ();
      if (u.Count > 0) r.Add ([rotulo, string.Join (", ", u)]);
    }
    string? D (string k) => p.Dados.GetValueOrDefault (k);
    Por ("IP", f.Ip);
    foreach (var m in f.Macs) Por ("MAC", m.Replace ('-', ':'));
    Por ("Tipo de MAC", Privado (f.Macs[^1]) ? "sorteado pelo aparelho" : "de fábrica");
    Por ("Fabricante da placa", Fabricante (f.Macs[^1]) ?? (Privado (f.Macs[^1]) ? "não dá para saber" : "fora da lista oficial"));
    Por ("Marca", p.UpnpMarca, D ("airplay.manufacturer"), D ("ipp.usb_MFG"));
    Por ("Modelo", p.UpnpModelo, D ("airplay.model"), D ("adb.name"), D ("cast.md"), D ("ipp.ty"));
    Por ("Nome que ele usa", D ("adb.given_name"), D ("cast.fn"), D ("amzn.n"), p.UpnpNome);
    Por ("Nome na rede", p.NomeRede);
    Por ("Nome no Windows", p.NomeWindows);
    Por ("Nome ao conectar", p.DhcpNome);
    Por ("Sistema ao conectar", p.DhcpClasse);
    Por ("Número de série", D ("airplay.serialNumber"), D ("adb.serial"));
    Por ("Versão do AirPlay", D ("airplay.fv"));
    // Alguns aparelhos repetem os serviços dos vizinhos. Se a lista é enorme, só valem os que trazem o nome dele.
    Por ("Serviços", (p.Servicos.Count > 12 ? p.Nomes.Keys : p.Servicos.Union (p.Nomes.Keys)).Select (s => NomeServico.GetValueOrDefault (s) ?? s).ToArray ());
    Por ("Portas abertas", p.Portas.Order ().Select (n => NomePorta.TryGetValue (n, out var t) ? $"{n} ({t})" : $"{n}").ToArray ());
    return r;
  }

  /// <summary>Tudo o que dá para saber, em frases. Começa pelo que o endereço MAC revela.</summary>
  internal static List<string> Explicar (string mac, Pistas? p)
  {
    var r = new List<string> ();
    if (Privado (mac)) r.Add ("O endereço MAC é sorteado pelo próprio aparelho, então não revela a marca. É comum em celulares, tablets e notebooks recentes.");
    else if (Fabricante (mac) is { } f)
      r.Add (SoPlaca.Any (x => f.Contains (x, StringComparison.OrdinalIgnoreCase))
          ? $"Pelo endereço MAC, a placa de rede é da {f}. Ela fornece peças para outras marcas, então a marca do aparelho pode ser outra."
          : $"Pelo endereço MAC, o fabricante é {f}.");
    else r.Add ("O endereço MAC não está na lista oficial de fabricantes.");
    if (p?.DhcpNome is not null) r.Add ($"Ao conectar, disse que se chama \"{p.DhcpNome}\".");
    if (p?.DhcpClasse is not null) r.Add ($"Ao conectar, informou o sistema \"{p.DhcpClasse}\".");
    if (p?.NomeRede is not null) r.Add ($"Na rede, usa o nome \"{p.NomeRede}\".");
    if (p?.UpnpModelo is not null) r.Add ($"Informou o modelo \"{p.UpnpModelo}\".");
    if (p is not null && ProcuraApple (p)) r.Add ("Procura outros aparelhos da Apple na rede.");
    if (p is not null && p.Servicos.Contains ("_FC9F5ED42C8A._tcp")) r.Add ("Anuncia o Quick Share, do Android.");
    if (p?.DhcpNome is null && p?.DhcpClasse is null)
      r.Add ("Ainda não o vi conectar. Desligue e religue o Wi-Fi dele: nessa hora muitos aparelhos dizem o nome.");
    return r;
  }

  internal static bool EhGenerico (string? n) => string.IsNullOrWhiteSpace (n) || Generico ().IsMatch (n);

  private static string Bonito (string n) => CultureInfo.GetCultureInfo ("pt-BR").TextInfo.ToTitleCase (n.Replace ('-', ' ').Replace ('_', ' ').ToLowerInvariant ());

  internal static Palpite Adivinhar (string mac, Pistas p, bool roteador, bool estePc)
  {
    var fab = Fabricante (mac);
    var f = fab ?? "";
    string? D (string k) => p.Dados.GetValueOrDefault (k);
    bool S (params string[] s) => s.Any (p.Servicos.Contains);
    var id = p.UpnpId ?? D ("airplay.deviceid") ?? D ("cast.id") ?? D ("adb.serial");
    var anunciado = new[] { D ("adb.given_name"), D ("cast.fn"), D ("amzn.n"), p.NomeWindows, p.Nomes.GetValueOrDefault ("_airplay._tcp"),
        p.Nomes.GetValueOrDefault ("_companion-link._tcp"), p.UpnpNome, p.DhcpNome, p.NomeRede }.FirstOrDefault (n => !EhGenerico (n));
    Palpite P (string nome, string tipo, string sub, string acho, string porque, int c) => new (nome, tipo, sub, acho, porque, c, id, anunciado);

    if (estePc) return OperatingSystem.IsAndroid () || OperatingSystem.IsIOS ()
        ? P ("Este celular", "celular", "", "este computador", "é onde o Minha Rede está aberto.", 3)
        : P ("Este PC", "notebook", "", "este computador", "é onde o Minha Rede está aberto.", 3);
    if (roteador)
      return P ("Roteador", "roteador", (p.UpnpNome ?? p.UpnpModelo ?? fab ?? "").Replace (" SMB", ""), "o roteador da casa", "é ele que dá a saída para a internet.", 3);
    if (p.Deco) return P ("Deco", "deco", "TP-Link", "um Deco, da TP-Link", "ele se identifica como Deco.", 3);

    if (D ("amzn.n") is { } || (p.UpnpModelo ?? "").StartsWith ("AFT"))
    {
      var n = (D ("amzn.n") ?? p.UpnpNome ?? "Fire TV").Replace ("FireTVStick", "Fire TV Stick");
      return P (n, "stick", "Amazon", "Fire TV, da Amazon", "o próprio aparelho informou o nome.", 3);
    }

    // Impressora
    var imp = p.Nomes.GetValueOrDefault ("_ipp._tcp") ?? p.Nomes.GetValueOrDefault ("_printer._tcp") ?? p.Nomes.GetValueOrDefault ("_pdl-datastream._tcp");
    if (imp is not null || S ("_ipp._tcp", "_printer._tcp", "_pdl-datastream._tcp") || p.Portas.Contains (9100))
    {
      var n = Regex.Replace (imp ?? D ("ipp.ty") ?? p.UpnpModelo ?? $"Impressora {f}".Trim (), @"\s*(series.*|\(.*\))$", "", RegexOptions.IgnoreCase).Trim ();
      return P (n, "impressora", "impressora", "impressora " + n, imp is null ? "ela aceita impressão pela rede." : "a própria impressora informou o modelo.", imp is null ? 2 : 3);
    }

    // TV, caixinhas e som
    var cast = D ("cast.md");
    var marcaAir = D ("airplay.manufacturer");
    var ehTv = marcaAir is not null && !marcaAir.Contains ("Apple") || (p.UpnpNome ?? "").Contains ("[TV]") || (cast ?? "").Contains ("BRAVIA") || S ("_samsungmsf._tcp");
    if (ehTv)
    {
      var marca = (marcaAir ?? p.UpnpMarca ?? f).Split (' ')[0];
      var modelo = (p.UpnpNome ?? p.Nomes.GetValueOrDefault ("_airplay._tcp") ?? cast ?? "").Replace ("[TV]", "").Trim ();
      var pol = Regex.Match (D ("airplay.model") ?? "", @"(?:^|\D)(\d\d)[A-Z]") is { Success: true } m1 ? m1 : Regex.Match (modelo, @"\((\d\d)\)");
      var n = pol.Success ? $"{marca} {pol.Groups[1].Value}\"" : modelo.Contains (marca, StringComparison.OrdinalIgnoreCase) ? modelo : $"{marca} {modelo}".Trim ();
      return P ("TV " + n, "tv", D ("airplay.model") ?? marca, $"TV {marca}", "a própria TV informou o modelo.", 3);
    }
    if (cast is not null)
    {
      var som = Regex.IsMatch (cast, "Nest|Home|Audio|Speaker", RegexOptions.IgnoreCase);
      return P (D ("cast.fn") ?? cast, som ? "echo" : "stick", cast == D ("cast.fn") ? fab ?? "Google Cast" : cast, cast, "o próprio aparelho informou o modelo.", 3);
    }
    if ((D ("airplay.model") ?? "").StartsWith ("AppleTV")) return P (anunciado ?? "Apple TV", "stick", "Apple", "Apple TV", "o próprio aparelho informou o modelo.", 3);
    if ((D ("airplay.model") ?? "").StartsWith ("AudioAccessory")) return P (anunciado ?? "HomePod", "echo", "Apple", "HomePod, da Apple", "o próprio aparelho informou o modelo.", 3);
    if (f.StartsWith ("Amazon"))
      return S ("_spotify-connect._tcp") ? P ("Echo", "echo", "Amazon", "Echo, da Amazon", "o fabricante é a Amazon e ele aceita música do Spotify.", 2)
          : P ("Aparelho da Amazon", "echo", "Amazon", "Echo ou Fire TV", "o fabricante é a Amazon.", 1);
    if (S ("_sonos._tcp") || f.StartsWith ("Sonos")) return P (anunciado ?? "Sonos", "echo", "Sonos", "caixa de som Sonos", "ela se anuncia como Sonos.", 3);

    // Celulares e computadores
    if (D ("adb.given_name") is { } cel) return P (cel, "celular", D ("adb.name") ?? "Android", "celular Android", "o próprio celular informou o nome.", 3);
    if (p.NomeWindows is { } pc && !EhGenerico (pc)) return P (Bonito (pc), "notebook", "PC com Windows", "computador com Windows", $"ele informou o nome {pc}.", 3);
    if (S ("_dosvc._tcp")) return P (p.Nomes.GetValueOrDefault ("_dosvc._tcp") ?? "PC com Windows", "notebook", "PC com Windows", "computador com Windows", "ele anuncia um serviço do Windows.", 3);
    if (p.Portas.Contains (445)) return P ("Computador", "notebook", fab ?? "", "computador", "ele aceita compartilhar arquivos, como um PC com Windows.", 2);
    // O que ele disse ao conectar
    var dhcp = EhGenerico (p.DhcpNome) ? null : p.DhcpNome!.Replace ('-', ' ');
    var classe = p.DhcpClasse ?? "";
    if (dhcp is not null && Regex.IsMatch (dhcp, @"watch\d*\b", RegexOptions.IgnoreCase))
      return P (dhcp, "relogio", "Smartwatch", "smartwatch", $"ao conectar, ele disse que se chama {p.DhcpNome}.", 3);
    if (classe.StartsWith ("android-dhcp"))
    {
      var versao = classe.Replace ("android-dhcp", "Android").Replace ('-', ' ');
      return P (dhcp ?? "Celular " + versao, "celular", versao, "aparelho com " + versao,
          dhcp is null ? "foi o que ele informou ao conectar." : $"ao conectar, ele disse que se chama {p.DhcpNome}.", dhcp is null ? 2 : 3);
    }
    if (classe.StartsWith ("MSFT")) return P (dhcp ?? "PC com Windows", "notebook", "PC com Windows", "computador com Windows", "foi o que ele informou ao conectar.", 3);
    var apple = dhcp ?? p.NomeRede ?? p.Nomes.GetValueOrDefault ("_companion-link._tcp") ?? "";
    if (Regex.IsMatch (apple, "iphone|ipad", RegexOptions.IgnoreCase) || p.Portas.Contains (62078) || PedeComoApple (p.DhcpLista) || S ("_apple-mobdev2._tcp"))
      return P (EhGenerico (apple) ? "iPhone ou iPad" : apple.Replace ('-', ' '), "celular", "Apple", "iPhone ou iPad", "ele usa um serviço dos aparelhos da Apple.", EhGenerico (apple) ? 2 : 3);
    if (Regex.IsMatch (apple, "macbook|imac|mac-?mini", RegexOptions.IgnoreCase) || S ("_companion-link._tcp") || ProcuraApple (p) || f.StartsWith ("Apple"))
      return P (EhGenerico (apple) ? "Aparelho da Apple" : apple.Replace ('-', ' '), apple.Contains ("mac", StringComparison.OrdinalIgnoreCase) ? "notebook" : "celular", "Apple", "aparelho da Apple", "ele usa ou procura serviços dos aparelhos da Apple.", 2);
    if (S ("_FC9F5ED42C8A._tcp") || (p.NomeRede ?? "").StartsWith ("Android", StringComparison.OrdinalIgnoreCase) && Privado (mac))
      return P ("Provável Android", "celular", "Não informou de quem é", "celular ou tablet Android", "ele se anuncia como Android na rede.", 1);

    // Casa inteligente
    if (f.StartsWith ("Tuya") || p.Portas.Contains (6668))
      return P ("Tuya", "casa", "casa inteligente", "aparelho de casa inteligente", "ele usa o sistema Tuya. Não sei se é lâmpada, tomada ou outro.", 2);
    if (S ("_hue._tcp", "_hap._tcp", "_homekit._tcp", "_matter._tcp", "_esphomelib._tcp", "_miio._udp") || f.StartsWith ("Espressif") || f.StartsWith ("Philips Lighting"))
      return P (anunciado ?? "Casa inteligente", "casa", fab ?? "", "aparelho de casa inteligente", "ele usa peças ou serviços comuns em casa inteligente.", 2);

    if (dhcp is not null && Privado (mac)) return P (dhcp, "celular", "Celular ou tablet", "celular ou tablet", $"ao conectar, ele disse que se chama {p.DhcpNome}.", 3);
    if (anunciado is not null) return P (anunciado, "outro", fab ?? "", "não sei o tipo", "só sei o nome que ele informou.", 1);
    if (Privado (mac)) return P ("Aparelho sem nome", "celular", "Endereço privado, comum em celulares", "celular", "ele usa endereço privado, comum em celulares.", 1);
    return fab is null ? P ("Aparelho sem nome", "outro", "Fabricante desconhecido", "não consegui descobrir", "ele não informou nada.", 1)
        : P ("Eletrônico sem nome", "outro", "Fabricante: " + fab, "algum eletrônico da casa", $"só sei que a placa de rede é da {fab}.", 1);
  }
}
