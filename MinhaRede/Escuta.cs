using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MinhaRede;

/// <summary>
///     Fica escutando o que os aparelhos dizem para todos na rede. O mais útil é o pedido de endereço (DHCP), feito
///     no instante em que alguém conecta: costuma trazer o nome e o sistema. Só escuta, nunca responde.
/// </summary>
internal sealed class Escuta (Action<string, Pistas> pediuEndereco, Action<string, Pistas> anunciou)
{
  internal void Iniciar ()
  {
#if !ANDROID && !IOS // no celular a porta 67 é proibida
    new Thread (() => Repetir (Dhcp)) { IsBackground = true, Name = "Dhcp" }.Start ();
#endif
    new Thread (() => Repetir (Mdns)) { IsBackground = true, Name = "Mdns" }.Start ();
  }

  private static void Repetir (Action<Placa> faz)
  {
    while (true)
    {
      try { if (Rede.AcharPlaca () is { } p) { faz (p); continue; } }
      catch (Exception e) when (e is SocketException or System.Net.NetworkInformation.NetworkInformationException) { /* porta ocupada ou rede caiu: tenta de novo */ }
      Thread.Sleep (15000);
    }
  }

  private void Dhcp (Placa p)
  {
    using var s = new Socket (AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 60000 };
    s.SetSocketOption (SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
    s.Bind (new IPEndPoint (IPAddress.Any, 67));
    var b = new byte[2000];
    for (var fim = DateTime.Now.AddMinutes (30); DateTime.Now < fim;)
    {
      int n;
      try { n = s.Receive (b); } catch (SocketException e) when (e.SocketErrorCode is SocketError.TimedOut or SocketError.MessageSize) { continue; }
      if (LerDhcp (b.AsSpan (0, n)) is { } r) pediuEndereco (r.Mac, r.Pistas);
    }
  }

  internal static (string Mac, Pistas Pistas)? LerDhcp (ReadOnlySpan<byte> b)
  {
    // 1 = pedido de um aparelho; depois do cabeçalho vem a marca 63 82 53 63.
    if (b.Length < 244 || b[0] != 1 || b[2] != 6 || b[236] != 0x63 || b[237] != 0x82 || b[238] != 0x53 || b[239] != 0x63) return null;
    var p = new Pistas ();
    for (var i = 240; i + 1 < b.Length && b[i] != 255;)
    {
      if (b[i] == 0) { i++; continue; }
      int op = b[i], tam = b[i + 1];
      if (i + 2 + tam > b.Length) break;
      var v = b.Slice (i + 2, tam);
      if (op == 12) p.DhcpNome = Descoberta.Limpo (Encoding.UTF8.GetString (v));
      else if (op == 60) p.DhcpClasse = Descoberta.Limpo (Encoding.UTF8.GetString (v));
      else if (op == 55) p.DhcpLista = string.Join (',', v.ToArray ());
      i += 2 + tam;
    }
    return (Rede.Texto (b.Slice (28, 6).ToArray ()), p);
  }

  private void Mdns (Placa p)
  {
    using var s = new Socket (AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 60000 };
    s.SetSocketOption (SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
    s.Bind (new IPEndPoint (IPAddress.Any, 5353));
    s.SetSocketOption (SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption (IPAddress.Parse ("224.0.0.251"), p.Ip));
    var b = new byte[9000];
    for (var fim = DateTime.Now.AddMinutes (10); DateTime.Now < fim;)
    {
      EndPoint de = new IPEndPoint (IPAddress.Any, 0);
      int n;
      try { n = s.ReceiveFrom (b, ref de); }
      catch (SocketException e) when (e.SocketErrorCode is SocketError.TimedOut or SocketError.MessageSize or SocketError.ConnectionReset) { continue; }
      var ip = ((IPEndPoint)de).Address;
      if (ip.Equals (p.Ip)) continue;
      var o = new Pistas ();
      try { Descoberta.Ler (b.AsSpan (0, n), o, ip.ToString (), []); }
      catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException) { continue; }
      anunciou (ip.ToString (), o);
    }
  }
}
