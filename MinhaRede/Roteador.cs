using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MinhaRede;

/// <summary>Senha: o roteador recusou, então não vale tentar de novo com ela.</summary>
internal sealed class ErroRoteador (string texto, bool senha = false) : Exception (texto)
{
  internal bool Senha => senha;
}

internal sealed record Acesso (string Usuario, string Senha, string Certificado);

internal sealed record Wan (string Interface, string Rotulo, bool Ligada, string? Ip = null, string? Gateway = null);

internal sealed record EstadoWan (List<Wan> Links, bool Divide, List<string> Usa);

/// <summary>
///     Lê a lista de nomes (DHCP) do TP-Link ER605. Entra, lê e sai em seguida, porque ele aceita uma sessão por vez.
///     Só muda uma coisa no roteador, e só quando você pede: a lista de aparelhos com a internet cortada. A senha fica em roteador.bin, cifrada pelo Windows para esta conta.
/// </summary>
internal sealed partial class Roteador (string pasta)
{
  private readonly object _trava = new ();
  private int _recusas;
  private string Arquivo => Path.Combine (pasta, "roteador.bin");

  internal DateTime? Quando { get; private set; }
  internal int Quantos { get; private set; }
  internal string? Erro { get; private set; }
  internal bool Configurado => File.Exists (Arquivo);
  internal string? Usuario => Abrir ()?.Usuario;

  /// <summary>Lê com a senha guardada. Null se não há senha ou se não deu; o motivo fica em Erro.</summary>
  internal List<(string Mac, string Nome)>? LerNomes (string endereco)
  {
    if (Abrir () is not { } a) return null;
    try { return Ler (endereco, a, out _); }
    catch (ErroRoteador e)
    {
      Erro = e.Message;
      if (e.Senha) Esquecer (); // insistir bloquearia a entrada no roteador
      return null;
    }
  }

  /// <summary>Primeira vez: confere a senha e só guarda se funcionar.</summary>
  internal List<(string Mac, string Nome)> Conectar (string endereco, string usuario, string senha)
  {
    var r = Ler (endereco, new (usuario, senha, ""), out var cert);
    Directory.CreateDirectory (pasta);
    var claro = JsonSerializer.SerializeToUtf8Bytes (new Acesso (usuario, senha, cert));
    File.WriteAllBytes (Arquivo, Cofre.Fechar (claro));
    CryptographicOperations.ZeroMemory (claro);
    return r;
  }

  internal void Esquecer ()
  {
    File.Delete (Arquivo);
    Quando = null;
  }

  private Acesso? Abrir ()
  {
    try { return File.Exists (Arquivo) ? JsonSerializer.Deserialize<Acesso> (Cofre.Abrir (File.ReadAllBytes (Arquivo))) : null; }
    catch (Exception e) when (e is CryptographicException or IOException or JsonException) { return null; }
  }

  internal DateTime? QuandoWan { get; private set; }
  internal string? ErroWan { get; private set; }

  /// <summary>O que o próprio roteador diz de cada entrada de internet.</summary>
  internal EstadoWan? LerWan (string endereco)
  {
    if (Abrir () is not { } a) return null;
    try
    {
      var r = Sessao (endereco, a, p => Wans (p ("/admin/online?form=state", Dados (new { method = "get" })), p ("/admin/balance?form=balance_basic", Dados (new { method = "get" })),
          p ("/admin/interface?form=status2", Dados (new { method = "get" }))), out _, LerBloqueio);
      (QuandoWan, ErroWan) = (DateTime.Now, null);
      return r;
    }
    catch (ErroRoteador e)
    {
      ErroWan = e.Message;
      if (e.Senha) Esquecer ();
      return null;
    }
  }

  // ---------- Cortar a internet de um aparelho (Firewall > MAC Filtering do ER605) ----------
  /// <summary>Quem está com a internet cortada, segundo o roteador. Null: ainda não li.</summary>
  internal HashSet<string>? Bloqueados { get; private set; }

  private const string Filtro = "/admin/mac_filter?form=";

  private static JsonElement Certo (JsonElement r) =>
      Codigo (r) == "0" ? r.GetProperty ("result") : throw new ErroRoteador ($"O roteador não aceitou o pedido de bloqueio (código {Codigo (r)}).");

  private static List<(string Mac, string Nome)> ListaBloqueio (Func<string, string, JsonElement> p) =>
      Certo (p (Filtro + "black_list", Dados (new { method = "get", @params = new { } }))) is { ValueKind: JsonValueKind.Array } l // vazia vem como {}
          ? l.EnumerateArray ().Select (x => (x.GetProperty ("mac").GetString ()!.ToUpperInvariant ().Replace (':', '-'), x.GetProperty ("name").GetString ()!)).ToList () : [];

  private static JsonElement ModoBloqueio (Func<string, string, JsonElement> p) => Certo (p (Filtro + "mode", Dados (new { method = "get", @params = new { } })));

  private bool LerBloqueio (Func<string, string, JsonElement> p)
  {
    try
    {
      var m = ModoBloqueio (p);
      Bloqueados = m.GetProperty ("enable").GetString () == "on" && m.GetProperty ("filter_mode").GetString () == "black" ? ListaBloqueio (p).Select (x => x.Mac).ToHashSet () : [];
      return true;
    }
    catch (Exception e) when (e is ErroRoteador || DeRede (e)) { return false; } // roteador sem essa função: o resto continua valendo
  }

  /// <summary>Corta ou libera a internet destes MACs e confere no roteador se ficou mesmo assim.</summary>
  internal void Cortar (string endereco, IReadOnlyCollection<string> macs, bool cortar)
  {
    if (Abrir () is not { } a) throw new ErroRoteador ("Falta a senha do roteador. Digite em Opções.");
    try
    {
      Sessao (endereco, a, p =>
      {
        // Ele devolve "interfaces" como lista, mas só aceita como texto (código 4004). "WAN" é só o caminho para a internet: a rede de casa continua.
        void Ligar (bool sim) => Certo (p (Filtro + "mode", Dados (new { method = "set", @params = new { enable = sim ? "on" : "off", filter_mode = "black", interfaces = sim ? "WAN" : "ALL" } })));
        void Tirar (Func<(string Mac, string Nome), bool> quais)
        {
          for (var l = ListaBloqueio (p); l.FindIndex (x => quais (x)) is >= 0 and var i;)
          {
            Certo (p (Filtro + "black_list", Dados (new { method = "delete", @params = new { key = l[i].Nome, index = i.ToString () } })));
            var agora = ListaBloqueio (p);
            if (agora.Count >= l.Count) throw new ErroRoteador ("O roteador não tirou o aparelho da lista de bloqueio.");
            l = agora;
          }
        }
        static string NomeNaLista (string mac) => "MR" + mac.Replace ("-", "");
        var modo = ModoBloqueio (p);
        var ligado = modo.GetProperty ("enable").GetString () == "on";
        if (modo.GetProperty ("filter_mode").GetString () != "black") throw new ErroRoteador ("O filtro do roteador está no modo \"só os permitidos\". Não mexi, para não derrubar ninguém.");
        // Filtro desligado com nomes meus na lista: sobra de um corte que não se completou.
        if (!ligado) Tirar (x => x.Nome == NomeNaLista (x.Mac));
        var lista = ListaBloqueio (p);
        if (cortar)
        {
          // Lista já preenchida com o filtro desligado: ligar cortaria também esses outros.
          if (!ligado && lista.Any (x => !macs.Contains (x.Mac))) throw new ErroRoteador ("Já há outros aparelhos na lista de bloqueio do roteador, que está desligada. Não mexi, para não cortar a internet deles.");
          foreach (var mac in macs.Where (m => lista.All (x => x.Mac != m)))
            Certo (p (Filtro + "black_list", Dados (new { method = "add", @params = new { index = 0, old = "add", @new = new { name = NomeNaLista (mac), mac }, key = "add" } })));
          if (!ligado)
            try { Ligar (true); }
            catch (ErroRoteador) { Tirar (x => x.Nome == NomeNaLista (x.Mac)); throw; }
        }
        else
        {
          Tirar (x => macs.Contains (x.Mac));
          if (ligado && ListaBloqueio (p).Count == 0) Ligar (false); // deixa o roteador como estava antes do primeiro corte
        }
        if (!LerBloqueio (p) || macs.Any (m => Bloqueados!.Contains (m) != cortar)) throw new ErroRoteador ("Pedi ao roteador, mas ao conferir ele não tinha mudado.");
        return 0;
      }, out _);
    }
    catch (ErroRoteador e) when (e.Senha) { Esquecer (); throw; }
  }

  internal static EstadoWan Wans (JsonElement estado, JsonElement divisao, JsonElement? portas = null)
  {
    // Endereço e saída (gateway) de cada porta: é o que diz qual operadora está ligada nela.
    var end = new Dictionary<string, (string?, string?)> ();
    if (portas is { } pt && Codigo (pt) == "0" && pt.GetProperty ("result").TryGetProperty ("normal", out var nl) && nl.ValueKind == JsonValueKind.Array)
      foreach (var x in nl.EnumerateArray ())
        if (x.TryGetProperty ("t_name", out var n) && n.GetString () is { } nome)
          end[nome] = (x.TryGetProperty ("ipaddr", out var ip) ? ip.GetString () : null, x.TryGetProperty ("gateway", out var g) ? g.GetString () : null);
    if (Codigo (estado) != "0") throw new ErroRoteador ($"O roteador não entregou o estado da internet (código {Codigo (estado)}).");
    var links = estado.GetProperty ("result").EnumerateArray ()
        .Select (x => new Wan (x.GetProperty ("interface").GetString ()!, x.TryGetProperty ("t_label", out var t) ? t.GetString () ?? "" : "", x.GetProperty ("state").GetString () == "up")).ToList ()
        .Select (w => end.TryGetValue (w.Interface, out var e) ? w with { Ip = e.Item1, Gateway = e.Item2 } : w).ToList ();
    var divide = false;
    var usa = new List<string> ();
    if (Codigo (divisao) == "0" && divisao.GetProperty ("result") is var d)
    {
      divide = d.TryGetProperty ("balance_state", out var b) && b.GetString () == "on";
      if (d.TryGetProperty ("use_iface", out var u) && u.ValueKind == JsonValueKind.Array) usa = u.EnumerateArray ().Select (x => x.GetString ()!).ToList ();
    }
    return new (links, divide, usa);
  }

  private static string Dados (object o) => "data=" + Uri.EscapeDataString (JsonSerializer.Serialize (o));

  private List<(string Mac, string Nome)> Ler (string endereco, Acesso a, out string certificado)
  {
    var nomes = Sessao (endereco, a, p => Nomes (p ("/admin/dhcps?form=client", Dados (new { method = "get", @params = new { } }))), out certificado);
    (Quando, Quantos, Erro) = (DateTime.Now, nomes.Count, null);
    return nomes;
  }

  /// <summary>Entra, faz o trabalho e sai logo: enquanto o app está dentro, ninguém mais consegue entrar.</summary>
  private T Sessao<T> (string endereco, Acesso a, Func<Func<string, string, JsonElement>, T> trabalho, out string certificado, Func<Func<string, string, JsonElement>, bool>? depois = null)
  {
    lock (_trava)
    {
      string visto = "";
      var outro = false;
      using var http = new HttpClient (new HttpClientHandler
      {
        UseProxy = false, AllowAutoRedirect = false,
        // O certificado dele é próprio, sem autoridade. Guardamos o da primeira vez e só aceitamos esse.
        ServerCertificateCustomValidationCallback = (_, c, _, _) =>
        {
          visto = c is null ? "" : c.GetCertHashString (HashAlgorithmName.SHA256);
          outro = a.Certificado != "" && visto != a.Certificado;
          return visto != "" && !outro;
        }
      }) { Timeout = TimeSpan.FromSeconds (10) };
      http.DefaultRequestHeaders.Referrer = new Uri (endereco + "/webpages/login.html"); // sem isto ele responde "Not Found"
      string? chave = null;

      JsonElement Pedir (string caminho, string corpo)
      {
        var r = http.PostAsync ($"{endereco}/cgi-bin/luci/;stok={chave}{caminho}", new StringContent (corpo, Encoding.ASCII, "application/x-www-form-urlencoded")).GetAwaiter ().GetResult ();
        using var d = JsonDocument.Parse (r.Content.ReadAsStringAsync ().GetAwaiter ().GetResult ());
        return d.RootElement.Clone ();
      }

      try
      {
        var publica = Pedir ("/login?form=login", Dados (new { method = "get" })).GetProperty ("result").GetProperty ("password");
        var ligado = Pedir ("/locale?form=lang", "operation=read").GetProperty ("result").GetProperty ("uptime").ToString ();
        var entrada = Pedir ("/login?form=login", Dados (new
        {
          method = "login",
          @params = new { username = a.Usuario, password = Cifrar ($"{a.Senha}_{ligado}", publica[0].GetString ()!, publica[1].GetString ()!) }
        }));
        switch (Codigo (entrada))
        {
          case "0": break;
          case "710": throw new ErroRoteador ("Alguém está com a página do roteador aberta. Saia dela (Logout) e tente de novo.");
          case "700":
            var restam = Achar (entrada, "attemptsAllowed");
            // Sem dizer quantas tentativas restam, costuma ser tropeço do roteador, não senha errada: só esquece a senha guardada na terceira vez seguida.
            throw new ErroRoteador ("Usuário ou senha incorretos." + (restam is null ? "" : $" Restam {restam} tentativas antes de o roteador bloquear."), restam is not null || a.Certificado == "" || ++_recusas > 2);
          case "709": throw new ErroRoteador ("O roteador bloqueou a entrada por excesso de tentativas. Espere e tente mais tarde.", true);
          case var c: throw new ErroRoteador ($"O roteador não deixou entrar (código {c}).", true);
        }
        chave = Achar (entrada, "stok") ?? throw new ErroRoteador ("O roteador respondeu de um jeito que eu não conheço.");
        _recusas = 0;
        T r;
        try { r = trabalho (Pedir); depois?.Invoke (Pedir); }
        finally { try { Pedir ("/admin/system?form=logout", Dados (new { method = "set" })); } catch (Exception e) when (DeRede (e)) { /* a sessão expira sozinha */ } }
        certificado = visto;
        return r;
      }
      catch (Exception e) when (outro && DeRede (e))
      {
        throw new ErroRoteador ("O roteador mudou de identidade (certificado). Se você o atualizou ou trocou, digite a senha de novo.", true);
      }
      catch (Exception e) when (DeRede (e)) { throw new ErroRoteador ("O roteador não respondeu como esperado."); }
    }
  }

  private static bool DeRede (Exception e) => e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or IOException or FormatException;

  private static string Codigo (JsonElement e) => e.TryGetProperty ("error_code", out var c) ? c.ToString () : "sem código";

  /// <summary>Como a página dele faz: RSA direto, com zeros no fim.</summary>
  internal static string Cifrar (string texto, string n, string e)
  {
    var t = Encoding.UTF8.GetBytes (texto);
    var bloco = new byte[n.Length / 2];
    if (t.Length > bloco.Length) throw new ErroRoteador ("Senha comprida demais.", true);
    t.CopyTo (bloco, 0);
    BigInteger Num (string h) => new (Convert.FromHexString (h), true, true);
    var c = BigInteger.ModPow (new BigInteger (bloco, true, true), Num (e), Num (n)).ToByteArray (true, true);
    return Convert.ToHexString (c).ToLowerInvariant ().PadLeft (n.Length, '0');
  }

  private static string? Achar (JsonElement e, string nome)
  {
    if (e.ValueKind != JsonValueKind.Object) return null;
    foreach (var p in e.EnumerateObject ())
      if (p.Name == nome) return p.Value.ToString ();
      else if (Achar (p.Value, nome) is { } v) return v;
    return null;
  }

  /// <summary>Procura os itens que têm um MAC, sem depender do nome exato de cada campo.</summary>
  internal static List<(string Mac, string Nome)> Nomes (JsonElement raiz)
  {
    if (Codigo (raiz) != "0") throw new ErroRoteador ($"O roteador não entregou a lista (código {Codigo (raiz)}).");
    var r = new List<(string, string)> ();
    var campos = "";
    var semCampo = false;
    void Ver (JsonElement e)
    {
      if (e.ValueKind == JsonValueKind.Array) { foreach (var x in e.EnumerateArray ()) Ver (x); return; }
      if (e.ValueKind != JsonValueKind.Object) return;
      var ps = e.EnumerateObject ().ToList ();
      var mac = ps.Where (p => p.Value.ValueKind == JsonValueKind.String).Select (p => p.Value.GetString ()!).FirstOrDefault (v => UmMac ().IsMatch (v));
      if (mac is null) { foreach (var p in ps) Ver (p.Value); return; }
      campos = string.Join (", ", ps.Select (p => p.Name));
      var campo = ps.Where (p => p.Value.ValueKind == JsonValueKind.String && Regex.IsMatch (p.Name, "name|host", RegexOptions.IgnoreCase) && !Regex.IsMatch (p.Name, "if|interface|vlan|net", RegexOptions.IgnoreCase))
          .OrderByDescending (p => p.Name.Contains ("host", StringComparison.OrdinalIgnoreCase)).Select (p => p.Value.GetString ()).FirstOrDefault ();
      semCampo |= campo is null;
      if (Descoberta.Limpo (campo ?? "") is { } n && n.Any (char.IsLetterOrDigit)) r.Add ((mac.ToUpperInvariant ().Replace (':', '-'), n));
    }
    Ver (raiz.TryGetProperty ("result", out var res) ? res : raiz);
    if (r.Count == 0 && semCampo) throw new ErroRoteador ($"Entrei, mas não achei os nomes. Campos recebidos: {campos}.");
    return r;
  }

  [GeneratedRegex (@"^([0-9A-Fa-f]{2}[-:]){5}[0-9A-Fa-f]{2}$")]
  private static partial Regex UmMac ();
}

#if !ANDROID && !IOS
/// <summary>Janela da senha. Fica fora da página para a senha não passar por ela.</summary>
internal sealed class SenhaRoteador : Form
{
  internal SenhaRoteador (Roteador rot, Func<string?> endereco, Action<List<(string Mac, string Nome)>> leu)
  {
    var e = DeviceDpi / 96f;
    int P (float n) => (int)(n * e);
    AutoScaleMode = AutoScaleMode.None;
    Text = "Senha do roteador (ER605)";
    FormBorderStyle = FormBorderStyle.FixedDialog;
    MaximizeBox = MinimizeBox = ShowInTaskbar = false;
    StartPosition = FormStartPosition.CenterParent;
    BackColor = Color.White;
    Font = new Font ("Segoe UI", 10);
    ClientSize = new Size (P (420), P (322));
    var roxo = Color.FromArgb (0x62, 0, 0xEE);

    Label L (string t, int y, int h, Color? cor = null) => new () { Text = t, Bounds = new Rectangle (P (20), P (y), P (380), P (h)), ForeColor = cor ?? Color.FromArgb (0x21, 0x21, 0x21), UseMnemonic = false };
    var texto = L ("Digite o usuário e a senha da página do roteador. O app lê nomes e o estado da internet, e só muda algo quando você manda cortar a internet de um aparelho. A senha fica cifrada neste PC.", 14, 62);
    var usuario = new TextBox { Bounds = new Rectangle (P (20), P (104), P (380), P (28)), Text = rot.Usuario ?? "admin", MaxLength = 64 };
    var senha = new TextBox { Bounds = new Rectangle (P (20), P (164), P (380), P (28)), UseSystemPasswordChar = true, MaxLength = 64 };
    var estado = L (rot.Erro ?? (rot.Configurado ? "Senha já guardada. Digite outra só se ela mudou." : "Antes, saia da página do roteador no navegador (Logout)."), 202, 62, Color.FromArgb (0x4A, 0x58, 0x68));
    Button B (string t, int x, int w, Color fundo, Color letra)
    {
      var b = new Button { Text = t, Bounds = new Rectangle (P (x), P (274), P (w), P (34)), FlatStyle = FlatStyle.Flat, BackColor = fundo, ForeColor = letra, Font = new Font ("Segoe UI Semibold", 10) };
      b.FlatAppearance.BorderSize = fundo == Color.White ? 1 : 0;
      return b;
    }
    var conectar = B ("Conectar", 290, 110, roxo, Color.White);
    var fechar = B ("Fechar", 172, 108, Color.White, roxo);
    var esquecer = B ("Esquecer senha", 20, 140, Color.White, roxo);
    esquecer.Visible = rot.Configurado;
    fechar.DialogResult = DialogResult.Cancel;
    (AcceptButton, CancelButton) = (conectar, fechar);
    esquecer.Click += (_, _) => { rot.Esquecer (); esquecer.Visible = false; estado.Text = "Senha apagada deste PC."; };
    conectar.Click += async (_, _) =>
    {
      if (senha.Text == "" || usuario.Text.Trim () == "") { estado.Text = "Preencha o usuário e a senha."; return; }
      conectar.Enabled = false;
      estado.ForeColor = Color.FromArgb (0x4A, 0x58, 0x68);
      estado.Text = "Lendo a lista do roteador…";
      var (u, s) = (usuario.Text.Trim (), senha.Text);
      senha.Clear ();
      try
      {
        var r = await Task.Run (() => rot.Conectar (endereco () ?? throw new ErroRoteador ("Este PC está sem rede."), u, s));
        leu (r);
        if (IsDisposed) return;
        estado.ForeColor = Color.FromArgb (0x0B, 0x7A, 0x3B);
        estado.Text = $"Pronto! Li {r.Count} nomes. Daqui em diante eu faço isso sozinho.";
        esquecer.Visible = true;
      }
      catch (Exception x) when (x is ErroRoteador or IOException or CryptographicException)
      {
        if (IsDisposed) return;
        estado.ForeColor = Color.FromArgb (0xC6, 0x28, 0x28);
        estado.Text = x.Message;
      }
      conectar.Enabled = true;
    };
    Controls.AddRange ([texto, L ("Usuário", 82, 22), usuario, L ("Senha", 142, 22), senha, estado, esquecer, fechar, conectar]);
    Shown += (_, _) => senha.Focus ();
  }
}
#endif
