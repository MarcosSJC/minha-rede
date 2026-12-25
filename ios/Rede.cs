using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MinhaRede;

/// <summary>Rede em que o aparelho está.</summary>
internal sealed record Placa (int Indice, IPAddress Ip, IPAddress Roteador, uint Inicio, uint Fim);

/// <summary>
///     Nesta versão o iPhone não vigia a rede: só acha o PC e mostra a tela dele. As funções de varredura existem porque
///     o código comum as chama, e respondem "não sei" (sem placa, nada é medido nem registrado).
/// </summary>
internal static class Rede
{
  internal static string Texto (byte[] b) => string.Join ("-", b.Take (6).Select (x => x.ToString ("X2")));
  internal static void Aprender (Dados d) { }
  internal static void Aprender (LeituraDecos r) { }
  internal static Placa? AcharPlaca () => null;
  internal static HashSet<string> MacsDestePc () => [];
  internal static string? Mac (Placa p, IPAddress ip) => null;
  internal static bool Ping (IPAddress ip, int ms = 900) => false;
  internal static Sonda Sondar (IPAddress a, IPAddress roteador) => new (a.ToString (), null, false, null);
  internal static (Dictionary<string, string> Macs, List<string> SemMac) Varrer (Placa p) => ([], []);

  internal static void EmParalelo<T> (IEnumerable<T> itens, int linhas, Action<T> faz) =>
      Parallel.ForEach (itens, new ParallelOptions { MaxDegreeOfParallelism = linhas }, x =>
      {
        try { faz (x); } catch (Exception) { /* uma resposta estranha não derruba o resto */ }
      });

  /// <summary>O endereço deste iPhone no Wi-Fi (en0).</summary>
  internal static IPAddress? MeuIp ()
  {
    try
    {
      return NetworkInterface.GetAllNetworkInterfaces ().Where (n => n.Name == "en0")
          .SelectMany (n => n.GetIPProperties ().UnicastAddresses).Select (u => u.Address)
          .FirstOrDefault (a => a.AddressFamily == AddressFamily.InterNetwork && a.GetAddressBytes () is not [169, 254, ..]);
    }
    catch (NetworkInformationException) { return null; }
  }

  /// <summary>Quem, no Wi-Fi de casa, atende na porta do Minha Rede. Só procura quando o endereço guardado não serviu.</summary>
  internal static IEnumerable<string> AcharPcs ()
  {
    if (MeuIp ()?.GetAddressBytes () is not { } eu) yield break;
    var achados = new ConcurrentBag<string> ();
    Task.WhenAll (Enumerable.Range (1, 254).Where (i => i != eu[3]).Select (async i =>
    {
      var ip = new IPAddress ([eu[0], eu[1], eu[2], (byte)i]);
      using var s = new Socket (AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
      using var prazo = new CancellationTokenSource (1500);
      try { await s.ConnectAsync (ip, Sincronia.Porta, prazo.Token).ConfigureAwait (false); achados.Add (ip.ToString ()); }
      catch (Exception e) when (e is SocketException or OperationCanceledException) { /* não é este */ }
    })).Wait ();
    foreach (var ip in achados) yield return ip;
  }
}
