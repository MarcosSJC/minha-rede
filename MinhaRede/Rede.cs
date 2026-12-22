using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace MinhaRede;

/// <summary>Placa ligada à rede de casa.</summary>
internal sealed record Placa (int Indice, IPAddress Ip, IPAddress Roteador, uint Inicio, uint Fim);

/// <summary>Acha quem responde na rede local. Só pergunta "quem está aí?" (ARP e ping), sem driver.</summary>
internal static class Rede
{
  [DllImport ("iphlpapi.dll")]
  private static extern int ResolveIpNetEntry2 (byte[] linha, IntPtr origem);

  [DllImport ("iphlpapi.dll")]
  private static extern int GetBestInterface (uint destino, out int indice);

  internal static uint Num (IPAddress ip)
  {
    var b = ip.GetAddressBytes ();
    return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
  }

  internal static IPAddress Ip (uint n) => new (new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n });

  private static bool Privado (IPAddress ip)
  {
    var b = ip.GetAddressBytes ();
    return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and < 32) || (b[0] == 192 && b[1] == 168);
  }

  /// <summary>Placa real (cabo ou Wi-Fi) com roteador na mesma rede. Ignora VPN e placas virtuais.</summary>
  internal static Placa? AcharPlaca ()
  {
    _ = GetBestInterface (0x08080808, out var melhor);
    var achadas = new List<Placa> ();
    foreach (var n in NetworkInterface.GetAllNetworkInterfaces ())
    {
      if (n.OperationalStatus != OperationalStatus.Up
          || n.NetworkInterfaceType is not (NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.Wireless80211)
          || n.Description.Contains ("Hyper-V") || n.Description.Contains ("Virtual") || n.Description.Contains ("Tailscale")
          || n.Description.Contains ("Wintun") || n.Description.Contains ("TAP-"))
        continue;
      var p = n.GetIPProperties ();
      foreach (var u in p.UnicastAddresses.Where (u => u.Address.AddressFamily == AddressFamily.InterNetwork && Privado (u.Address)))
      {
        // Rede doméstica é /24. Redes maiores são cortadas no trecho /24 deste PC.
        var prefixo = Math.Clamp (u.PrefixLength, 24, 30);
        var mascara = uint.MaxValue << (32 - prefixo);
        var rede = Num (u.Address) & mascara;
        var gw = p.GatewayAddresses.Select (g => g.Address).FirstOrDefault (g => g.AddressFamily == AddressFamily.InterNetwork
            && (Num (g) & (uint.MaxValue << (32 - Math.Max (1, u.PrefixLength)))) == (Num (u.Address) & (uint.MaxValue << (32 - Math.Max (1, u.PrefixLength)))));
        if (gw is not null)
          achadas.Add (new Placa (p.GetIPv4Properties ().Index, u.Address, gw, rede + 1, (rede | ~mascara) - 1));
      }
    }
    return achadas.FirstOrDefault (a => a.Indice == melhor) ?? achadas.FirstOrDefault ();
  }

  internal static HashSet<string> MacsDestePc () => NetworkInterface.GetAllNetworkInterfaces ()
      .Select (n => n.GetPhysicalAddress ().GetAddressBytes ()).Where (b => b.Length == 6 && b.Any (x => x != 0))
      .Select (Texto).ToHashSet ();

  internal static string Texto (byte[] b) => string.Join ("-", b.Take (6).Select (x => x.ToString ("X2")));

  /// <summary>
  ///     Pergunta de novo ao aparelho o MAC dele. ResolveIpNetEntry2 apaga o que o Windows lembrava antes de
  ///     perguntar, então quem já saiu não aparece por engano.
  /// </summary>
  internal static string? Mac (Placa p, IPAddress ip)
  {
    var l = new byte[88]; // MIB_IPNET_ROW2
    l[0] = 2; // IPv4
    ip.GetAddressBytes ().CopyTo (l, 4);
    BitConverter.GetBytes (p.Indice).CopyTo (l, 28);
    if (ResolveIpNetEntry2 (l, IntPtr.Zero) != 0 || BitConverter.ToInt32 (l, 72) != 6)
      return null;
    var mac = l[40..46];
    return mac.All (x => x == 0) || (mac[0] & 1) == 1 ? null : Texto (mac);
  }

  internal static bool Ping (IPAddress ip, int ms = 900)
  {
    try
    {
      using var p = new Ping ();
      return p.Send (ip, ms).Status == IPStatus.Success;
    }
    catch (Exception e) when (e is PingException or InvalidOperationException)
    {
      return false;
    }
  }

  /// <summary>Presente = respondeu ao ARP OU ao ping. Quem só respondeu ao ping ganha outra chance de dizer o MAC.</summary>
  internal static (Dictionary<string, string> Macs, List<string> SemMac) Varrer (Placa p)
  {
    var macs = new ConcurrentDictionary<string, string> ();
    var semMac = new ConcurrentBag<string> ();
    // Este PC pode ter dois IPs na mesma rede (cabo e Wi-Fi). Nenhum deles é "outro aparelho".
    var meus = NetworkInterface.GetAllNetworkInterfaces ().SelectMany (n => n.GetIPProperties ().UnicastAddresses).Select (u => u.Address).ToHashSet ();
    EmParalelo (Enumerable.Range (0, (int)(p.Fim - p.Inicio + 1)).Select (i => Ip (p.Inicio + (uint)i)).Where (ip => !meus.Contains (ip)), 64, ip =>
    {
      var mac = Mac (p, ip);
      if (mac is null && Ping (ip))
      {
        for (var i = 0; i < 3 && mac is null; i++)
          mac = Mac (p, ip);
        if (mac is null)
          semMac.Add (ip.ToString ());
      }
      if (mac is not null)
        macs[mac] = ip.ToString ();
    });
    return (new (macs), semMac.ToList ());
  }

  /// <summary>Linhas próprias: as chamadas do Windows travam a linha até 3 s e entupiriam o resto do programa.</summary>
  internal static void EmParalelo<T> (IEnumerable<T> itens, int linhas, Action<T> faz)
  {
    var fila = new ConcurrentQueue<T> (itens);
    var ts = Enumerable.Range (0, Math.Min (linhas, fila.Count)).Select (_ => new Thread (() =>
    {
      while (fila.TryDequeue (out var x))
        try { faz (x); } catch (Exception) { /* um aparelho com resposta estranha não derruba a varredura */ }
    }, 256 * 1024) { IsBackground = true }).ToList ();
    ts.ForEach (t => t.Start ());
    ts.ForEach (t => t.Join ());
  }
}
