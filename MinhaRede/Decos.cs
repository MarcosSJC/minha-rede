using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MinhaRede;

internal sealed record AcessoDecos (string Senha, string Endereco, string Certificado);

/// <summary>Como um aparelho está ligado, segundo os Decos.</summary>
internal sealed record Ligacao (bool Cabo, string? Banda, string? DecoMac, bool Visitas, string? Ip = null);

internal sealed record LeituraDecos (Dictionary<string, Ligacao> Clientes, Dictionary<string, string> Nomes);

/// <summary>
///     Lê dos Decos (TP-Link Deco M4) quem está no cabo ou no Wi-Fi e em qual Deco. Só lê, não muda nada.
///     A página deles cifra tudo: RSA para a senha e a assinatura, AES para os dados. A senha fica em decos.bin, cifrada pelo Windows.
/// </summary>
internal sealed class Decos (string pasta)
{
  private readonly object _trava = new ();
  private string Arquivo => Path.Combine (pasta, "decos.bin");

  /// <summary>Só para achar defeitos: conta quantos itens cada pergunta trouxe, sem nomes nem endereços.</summary>
  internal static Action<string>? Diag { get; set; }

  internal DateTime? Quando { get; private set; }
  internal string? Erro { get; private set; }
  internal bool Configurado => File.Exists (Arquivo);
  internal string? Endereco => Abrir ()?.Endereco;

  internal LeituraDecos? Ler (IEnumerable<string>? outros = null)
  {
    if (Abrir () is not { } a) return null;
    try
    {
      var r = Sessao (a.Endereco, a.Senha, a.Certificado, out _);
      (Quando, Erro) = (DateTime.Now, null);
      return r;
    }
    catch (ErroRoteador e) when (!e.Senha && outros?.Where (x => x != a.Endereco).ToList () is { Count: > 0 } l)
    {
      // O Deco guardado mudou de endereço ou não é o principal: procura nos outros, com a mesma senha.
      try { return Conectar (l, a.Senha).Leitura; }
      catch (ErroRoteador x) { Erro = x.Message; if (x.Senha) Esquecer (); return null; }
    }
    catch (ErroRoteador e)
    {
      Erro = e.Message;
      if (e.Senha) Esquecer (); // insistir bloquearia a entrada nos Decos
      return null;
    }
  }

  /// <summary>Primeira vez: tenta os Decos na ordem até um responder. Senha errada para tudo na hora, para não somar tentativas.</summary>
  internal (LeituraDecos Leitura, string Endereco) Conectar (IEnumerable<string> enderecos, string senha)
  {
    ErroRoteador? ultimo = null;
    foreach (var e in enderecos)
    {
      LeituraDecos r;
      string cert;
      try { r = Sessao (e, senha, "", out cert); }
      catch (ErroRoteador x) when (!x.Senha) { ultimo = x; continue; }
      Directory.CreateDirectory (pasta);
      var claro = JsonSerializer.SerializeToUtf8Bytes (new AcessoDecos (senha, e, cert));
      File.WriteAllBytes (Arquivo, Cofre.Fechar (claro));
      CryptographicOperations.ZeroMemory (claro);
      (Quando, Erro) = (DateTime.Now, null);
      return (r, e);
    }
    throw ultimo ?? new ErroRoteador ("Não achei nenhum Deco na rede.");
  }

  internal void Esquecer ()
  {
    File.Delete (Arquivo);
    Quando = null;
  }

  private AcessoDecos? Abrir ()
  {
    try { return File.Exists (Arquivo) ? JsonSerializer.Deserialize<AcessoDecos> (Cofre.Abrir (File.ReadAllBytes (Arquivo))) : null; }
    catch (Exception e) when (e is CryptographicException or IOException or JsonException) { return null; }
  }

  private LeituraDecos Sessao (string endereco, string senha, string certificado, out string visto)
  {
    lock (_trava)
    {
      var v = "";
      var outro = false;
      var cookies = new System.Net.CookieContainer ();
      using var http = new HttpClient (new HttpClientHandler
      {
        UseProxy = false, AllowAutoRedirect = false, CookieContainer = cookies,
        ServerCertificateCustomValidationCallback = (_, c, _, _) =>
        {
          v = c is null ? "" : c.GetCertHashString (HashAlgorithmName.SHA256);
          outro = certificado != "" && v != certificado;
          return v != "" && !outro;
        }
      }) { Timeout = TimeSpan.FromSeconds (20) };
      http.DefaultRequestHeaders.Referrer = new Uri (endereco + "/webpages/index.html");
      var stok = "";

      string Post (string caminho, string corpo)
      {
        // Como a página deles: corpo no formato de formulário, mas anunciado como JSON.
        var c = new StringContent (corpo, Encoding.ASCII);
        c.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse (corpo.StartsWith ("sign=") ? "application/json; charset=UTF-8" : "application/x-www-form-urlencoded");
        var r = http.PostAsync ($"{endereco}/cgi-bin/luci/;stok={stok}{caminho}", c).GetAwaiter ().GetResult ();
        return r.Content.ReadAsStringAsync ().GetAwaiter ().GetResult ();
      }

      try
      {
        using var dSenha = JsonDocument.Parse (Post ("/login?form=keys", "operation=read"));
        var ps = dSenha.RootElement.GetProperty ("result").GetProperty ("password");
        using var dChave = JsonDocument.Parse (Post ("/login?form=auth", "operation=read"));
        var ch = dChave.RootElement.GetProperty ("result");
        var (n, e) = (ch.GetProperty ("key")[0].GetString ()!, ch.GetProperty ("key")[1].GetString ()!);
        var seq = long.Parse (ch.GetProperty ("seq").ToString ());
        var cifra = new CifraDeco (n, e, seq, Md5 ("admin" + senha));

        JsonElement Pedir (string caminho, object o, bool entrada = false)
        {
          var resp = Post (caminho, cifra.Corpo (JsonSerializer.Serialize (o), entrada));
          using var d = JsonDocument.Parse (resp);
          if (d.RootElement.TryGetProperty ("data", out var dd) && dd.ValueKind == JsonValueKind.String)
          {
            using var claro = JsonDocument.Parse (cifra.Abrir (dd.GetString ()!));
            return claro.RootElement.Clone ();
          }
          return d.RootElement.Clone ();
        }

        var entrada = Pedir ("/login?form=login", new { @params = new { password = Rsa (senha, ps[0].GetString ()!, ps[1].GetString ()!) }, operation = "login" }, true);
        var cod = Codigo (entrada);
        if (cod != "0")
        {
          var restam = entrada.TryGetProperty ("result", out var rr) && rr.ValueKind == JsonValueKind.Object && rr.TryGetProperty ("attemptsAllowed", out var at) ? at.ToString () : null;
          throw cod switch
          {
            "-5002" => new ErroRoteador ("Senha incorreta." + (restam is null ? "" : $" Restam {restam} tentativas antes de o Deco bloquear."), true),
            "-5003" or "-5004" => new ErroRoteador ("O Deco bloqueou a entrada por excesso de tentativas. Espere e tente mais tarde.", true),
            _ => new ErroRoteador ($"O Deco não deixou entrar (código {cod}). Resposta: {Resumo (entrada)}", true)
          };
        }
        stok = entrada.GetProperty ("result").GetProperty ("stok").GetString () ?? throw new ErroRoteador ("O Deco respondeu de um jeito que eu não conheço.");
        try
        {
          var aparelhos = Pedir ("/admin/device?form=device_list", new { operation = "read" });
          // A lista geral não diz em qual Deco cada um está (vem "1"): pergunta Deco por Deco. Sem lista de Decos, usa a geral.
          var macs = MacsDecos (aparelhos).ToList ();
          // Um Deco secundário só fala de si e devolve a lista de clientes vazia: precisa ser o principal.
          if (macs.Count > 0 && !Lista (aparelhos, "device_list").Any (x => Texto (x, "role") == "master"))
            throw new ErroRoteador ($"O Deco {endereco.Replace ("https://", "")} não é o principal.");
          var r = macs.Count == 0 ? Ler (aparelhos, Pedir ("/admin/client?form=client_list", new { operation = "read", @params = new { device_mac = "default" } })) : new LeituraDecos ([], Ler (aparelhos, JsonDocument.Parse ("{\"error_code\":0}").RootElement).Nomes);
          // Uma pergunta por vez: o Deco leva uns 4 s em cada e não aguenta perguntas ao mesmo tempo.
          Diag?.Invoke ($"device_list: {macs.Count} Decos, código {Codigo (aparelhos)}, forma: {Forma (aparelhos)}");
          foreach (var mac in macs)
          {
            var cl = Pedir ("/admin/client?form=client_list", new { operation = "read", @params = new { device_mac = mac } });
            Diag?.Invoke ($"client_list Deco {macs.IndexOf (mac) + 1}: código {Codigo (cl)}, {Lista (cl, "client_list").Count ()} itens, forma: {Forma (cl)}");
            Juntar (r, Ler (aparelhos, cl), Mac (mac));
          }
          visto = v;
          return r;
        }
        finally { try { Pedir ("/admin/system?form=logout", new { operation = "logout" }); } catch (Exception x) when (DeRede (x)) { /* a sessão expira sozinha */ } }
      }
      catch (Exception x) when (outro && DeRede (x))
      {
        throw new ErroRoteador ("O Deco mudou de identidade (certificado). Se você o atualizou ou trocou, digite a senha de novo.", true);
      }
      catch (Exception x) when (DeRede (x)) { throw new ErroRoteador ($"O Deco {endereco.Replace ("https://", "")} não respondeu como esperado ({x.GetType ().Name}: {x.Message})."); }
    }
  }

  /// <summary>Só os nomes dos campos e os tipos, nunca os valores.</summary>
  private static string Forma (JsonElement e, int n = 0) => n > 3 ? "…" : e.ValueKind switch
  {
    JsonValueKind.Object => "{" + string.Join (",", e.EnumerateObject ().Take (14).Select (p => p.Name + ":" + Forma (p.Value, n + 1))) + "}",
    JsonValueKind.Array => $"[{e.GetArrayLength ()}x" + (e.GetArrayLength () > 0 ? Forma (e[0], n + 1) : "") + "]",
    _ => e.ValueKind.ToString ()[..3]
  };

  private static string Resumo (JsonElement e)
  {
    var t = e.GetRawText ();
    return t.Length > 160 ? t[..160] + "…" : t;
  }

  private static void Juntar (LeituraDecos todos, LeituraDecos deUm, string deco)
  {
    foreach (var (mac, l) in deUm.Clientes)
      todos.Clientes[mac] = l with { DecoMac = l.DecoMac ?? deco };
  }

  private static IEnumerable<string> MacsDecos (JsonElement aparelhos) =>
      Lista (aparelhos, "device_list").Select (x => Texto (x, "mac")).OfType<string> ().ToList ();

  /// <summary>Monta o resultado sem depender de todos os campos existirem.</summary>
  internal static LeituraDecos Ler (JsonElement aparelhos, JsonElement clientes)
  {
    if (Codigo (clientes) != "0") throw new ErroRoteador ($"O Deco não entregou a lista (código {Codigo (clientes)}).");
    var nomes = new Dictionary<string, string> ();
    foreach (var d in Lista (aparelhos, "device_list"))
      if (Texto (d, "mac") is { } m)
      {
        var nome = Base64 (Texto (d, "custom_nickname")) ?? Base64 (Texto (d, "nickname")) ?? Texto (d, "device_model");
        if (!string.IsNullOrWhiteSpace (nome)) nomes[Mac (m)] = nome.Trim ();
      }
    var r = new Dictionary<string, Ligacao> ();
    foreach (var c in Lista (clientes, "client_list"))
    {
      if (Texto (c, "mac") is not { } m) continue;
      if (c.TryGetProperty ("online", out var on) && on.ValueKind == JsonValueKind.False) continue;
      var tipo = (Texto (c, "wire_type") ?? "").ToLowerInvariant ();
      var con = (Texto (c, "connection_type") ?? "").ToLowerInvariant ();
      var cabo = tipo == "wired" || con == "wired";
      var banda = cabo ? null : con.Contains ("2_4") || con.Contains ("2.4") ? "2,4 GHz" : con.Contains ('5') ? "5 GHz" : con.Contains ('6') ? "6 GHz" : null;
      var deco = Texto (c, "access_host") ?? Texto (c, "device_mac") ?? Texto (c, "access_device");
      // access_host vem como "1" neste modelo: só vale se for um MAC de verdade.
      r[Mac (m)] = new (cabo, banda, deco is not null && System.Text.RegularExpressions.Regex.IsMatch (deco, "^([0-9A-Fa-f]{2}[-:]){5}[0-9A-Fa-f]{2}$") ? Mac (deco) : null, (Texto (c, "interface") ?? "") == "guest", Texto (c, "ip"));
    }
    return new (r, nomes);
  }

  private static IEnumerable<JsonElement> Lista (JsonElement raiz, string nome) =>
      raiz.TryGetProperty ("result", out var res) && res.ValueKind == JsonValueKind.Object && res.TryGetProperty (nome, out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray () : [];

  private static string? Texto (JsonElement e, string nome) => e.TryGetProperty (nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString () : null;

  private static string? Base64 (string? s)
  {
    if (string.IsNullOrEmpty (s)) return null;
    try { return Encoding.UTF8.GetString (Convert.FromBase64String (s)); }
    catch (FormatException) { return s; }
  }

  internal static string Mac (string m) => m.Trim ().ToUpperInvariant ().Replace (':', '-');

  private static string Codigo (JsonElement e) => e.TryGetProperty ("error_code", out var c) ? c.ToString () : "sem código";

  private static bool DeRede (Exception e) => e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or IOException or FormatException or CryptographicException or IndexOutOfRangeException;

  internal static string Md5 (string s) => Convert.ToHexString (MD5.HashData (Encoding.UTF8.GetBytes (s))).ToLowerInvariant ();

  /// <summary>RSA com enchimento PKCS#1 v1.5, saída em hexadecimal, como a página do Deco faz.</summary>
  internal static string Rsa (string texto, string n, string e)
  {
    BigInteger Num (string h) => new (Convert.FromHexString (h.Length % 2 == 1 ? "0" + h : h), true, true);
    var mod = Num (n);
    var k = (int)((mod.GetBitLength () + 7) / 8);
    var m = Encoding.UTF8.GetBytes (texto);
    if (m.Length > k - 11) throw new ErroRoteador ("Senha comprida demais.", true);
    var em = new byte[k];
    em[1] = 2;
    var ps = new byte[k - m.Length - 3];
    for (var i = 0; i < ps.Length; i++)
      do ps[i] = (byte)RandomNumberGenerator.GetInt32 (1, 256); while (ps[i] == 0);
    ps.CopyTo (em, 2);
    m.CopyTo (em, k - m.Length);
    var c = BigInteger.ModPow (new BigInteger (em, true, true), Num (e), mod).ToByteArray (true, true);
    return Convert.ToHexString (c).ToLowerInvariant ().PadLeft (k * 2, '0');
  }
}

/// <summary>A troca cifrada com o Deco: chave AES desta sessão e assinatura RSA de cada pedido.</summary>
internal sealed class CifraDeco
{
  private readonly string _n, _e, _hash, _chave, _iv;
  private readonly long _seq;

  internal CifraDeco (string n, string e, long seq, string hash, string? chave = null, string? iv = null)
  {
    (_n, _e, _seq, _hash) = (n, e, seq, hash);
    string Digitos () => string.Concat (Enumerable.Range (0, 16).Select (_ => (char)('0' + RandomNumberGenerator.GetInt32 (10))));
    (_chave, _iv) = (chave ?? Digitos (), iv ?? Digitos ());
  }

  private Aes NovaAes ()
  {
    var a = Aes.Create ();
    (a.Key, a.IV, a.Mode, a.Padding) = (Encoding.UTF8.GetBytes (_chave), Encoding.UTF8.GetBytes (_iv), CipherMode.CBC, PaddingMode.PKCS7);
    return a;
  }

  internal string Fechar (string texto)
  {
    using var a = NovaAes ();
    return Convert.ToBase64String (a.EncryptCbc (Encoding.UTF8.GetBytes (texto), a.IV));
  }

  internal string Abrir (string base64)
  {
    using var a = NovaAes ();
    return Encoding.UTF8.GetString (a.DecryptCbc (Convert.FromBase64String (base64), a.IV));
  }

  internal string Assinatura (long s, bool entrada)
  {
    var t = (entrada ? $"k={_chave}&i={_iv}&" : "") + $"h={_hash}&s={s}";
    var r = new StringBuilder ();
    for (var i = 0; i < t.Length; i += 53) r.Append (Decos.Rsa (t.Substring (i, Math.Min (53, t.Length - i)), _n, _e));
    return r.ToString ();
  }

  internal string Corpo (string json, bool entrada)
  {
    var dados = Fechar (json);
    return $"sign={Assinatura (_seq + dados.Length, entrada)}&data={Uri.EscapeDataString (dados)}";
  }
}

/// <summary>Janela da senha dos Decos. Fica fora da página para a senha não passar por ela.</summary>
#if !ANDROID && !IOS
internal sealed class SenhaDecos : Form
{
  internal SenhaDecos (Decos decos, Func<List<string>> enderecos, Action<LeituraDecos> leu)
  {
    var e = DeviceDpi / 96f;
    int P (float n) => (int)(n * e);
    AutoScaleMode = AutoScaleMode.None;
    Text = "Senha dos Decos";
    FormBorderStyle = FormBorderStyle.FixedDialog;
    MaximizeBox = MinimizeBox = ShowInTaskbar = false;
    StartPosition = FormStartPosition.CenterParent;
    BackColor = Color.White;
    Font = new Font ("Segoe UI", 10);
    ClientSize = new Size (P (420), P (290));
    var roxo = Color.FromArgb (0x62, 0, 0xEE);

    Label L (string t, int y, int h, Color? cor = null) => new () { Text = t, Bounds = new Rectangle (P (20), P (y), P (380), P (h)), ForeColor = cor ?? Color.FromArgb (0x21, 0x21, 0x21), UseMnemonic = false };
    var texto = L ("Digite a senha dos Decos. Normalmente é a senha da sua conta TP-Link, a mesma do aplicativo Deco no celular. O app só lê se cada aparelho está no cabo ou no Wi-Fi e em qual Deco, não muda nada. A senha fica cifrada neste PC.", 14, 84);
    var senha = new TextBox { Bounds = new Rectangle (P (20), P (128), P (380), P (28)), UseSystemPasswordChar = true, MaxLength = 64 };
    var estado = L (decos.Erro ?? (decos.Configurado ? "Senha já guardada. Digite outra só se ela mudou." : "Se errar, eu não tento de novo sozinho, para o Deco não bloquear."), 168, 62, Color.FromArgb (0x4A, 0x58, 0x68));
    Button B (string t, int x, int w, Color fundo, Color letra)
    {
      var b = new Button { Text = t, Bounds = new Rectangle (P (x), P (242), P (w), P (34)), FlatStyle = FlatStyle.Flat, BackColor = fundo, ForeColor = letra, Font = new Font ("Segoe UI Semibold", 10) };
      b.FlatAppearance.BorderSize = fundo == Color.White ? 1 : 0;
      return b;
    }
    var conectar = B ("Conectar", 290, 110, roxo, Color.White);
    var fechar = B ("Fechar", 172, 108, Color.White, roxo);
    var esquecer = B ("Esquecer senha", 20, 140, Color.White, roxo);
    esquecer.Visible = decos.Configurado;
    fechar.DialogResult = DialogResult.Cancel;
    (AcceptButton, CancelButton) = (conectar, fechar);
    esquecer.Click += (_, _) => { decos.Esquecer (); esquecer.Visible = false; estado.Text = "Senha apagada deste PC."; };
    conectar.Click += async (_, _) =>
    {
      if (senha.Text == "") { estado.Text = "Digite a senha."; return; }
      conectar.Enabled = false;
      estado.ForeColor = Color.FromArgb (0x4A, 0x58, 0x68);
      estado.Text = "Lendo os Decos…";
      var s = senha.Text;
      senha.Clear ();
      try
      {
        var (r, _) = await Task.Run (() => decos.Conectar (enderecos (), s));
        leu (r);
        if (IsDisposed) return;
        estado.ForeColor = Color.FromArgb (0x0B, 0x7A, 0x3B);
        estado.Text = $"Pronto! Os Decos mostraram {r.Clientes.Count} aparelhos. Daqui em diante eu faço isso sozinho.";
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
    Controls.AddRange ([texto, L ("Senha", 106, 22), senha, estado, esquecer, fechar, conectar]);
    Shown += (_, _) => senha.Focus ();
  }
}
#endif
