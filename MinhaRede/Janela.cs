using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace MinhaRede;

/// <summary>Janela com a tela e ícone na área de notificação. Fechar a janela não para a vigilância.</summary>
internal sealed class Janela : Form
{
  private const string ChaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";
  private const string NomeInicio = "MinhaRede";

  [DllImport ("dwmapi.dll")]
  private static extern int DwmSetWindowAttribute (IntPtr hwnd, int atributo, ref int valor, int tamanho);

  private readonly WebView2 _tela = new () { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb (0xF3, 0xF7, 0xFC) };
  private readonly NotifyIcon _bandeja = new ();
  private readonly Icon _normal = Icone (false), _alerta = Icone (true);
  private readonly Vigilante _vigilante;
  private readonly string _pasta;
  private bool _esconder, _sair, _pronta;
  private static readonly JsonSerializerOptions Op = new (JsonSerializerDefaults.Web);

  internal Janela (string pasta, string? copia, bool escondida)
  {
    (_pasta, _esconder) = (pasta, escondida);
    Directory.CreateDirectory (pasta);
    Text = "Minha Rede";
    Icon = new Icon (typeof (Janela).Assembly.GetManifestResourceStream ("MinhaRede.ico")!);
    BackColor = _tela.DefaultBackgroundColor;
    StartPosition = FormStartPosition.CenterScreen;
    AutoScaleMode = AutoScaleMode.Dpi;
    var e = DeviceDpi / 96.0;
    var area = Screen.PrimaryScreen!.WorkingArea;
    ClientSize = new Size ((int)Math.Min (1280 * e, area.Width * .95), (int)Math.Min (800 * e, area.Height * .9));
    MinimumSize = new Size ((int)Math.Min (980 * e, area.Width * .9), (int)Math.Min (640 * e, area.Height * .85));
    Controls.Add (_tela);

    _vigilante = new Vigilante (new Arquivos (pasta), new Copia (copia));
    _vigilante.Mudou += () => NaTela (Atualizar);
    _vigilante.Avisar += a => NaTela (() => Alarme.Tocar (a, Mostrar));

    var menu = new ContextMenuStrip { Font = new Font ("Segoe UI", 10.5f) };
    menu.Items.Add ("Abrir", null, (_, _) => Mostrar ());
    menu.Items.Add ("Verificar agora", null, (_, _) => _vigilante.VerificarJa ());
    menu.Items.Add (new ToolStripSeparator ());
    menu.Items.Add ("Sair", null, (_, _) => Sair ());
    _bandeja.Icon = _normal;
    _bandeja.Text = "Minha Rede";
    _bandeja.ContextMenuStrip = menu;
    _bandeja.MouseClick += (_, m) => { if (m.Button == MouseButtons.Left) { if (Visible && WindowState != FormWindowState.Minimized) Hide (); else Mostrar (); } };
    _bandeja.Visible = true;
    SystemEvents.PowerModeChanged += (_, m) => { if (m.Mode == PowerModes.Resume) _vigilante.Acordou (); };

    _ = Handle; // cria a janela mesmo escondida, para receber mensagens
    _vigilante.Iniciar ();
    new Sincronia (pasta, _vigilante).Escutar (); // o celular chama aqui para trocar os cadastros
  }

  private void NaTela (Action faz)
  {
    if (IsHandleCreated && !IsDisposed) try { BeginInvoke (faz); } catch (InvalidOperationException) { /* fechando */ }
  }

  protected override void SetVisibleCore (bool v)
  {
    if (_esconder && v) { _esconder = false; v = false; }
    base.SetVisibleCore (v);
  }

  protected override void OnHandleCreated (EventArgs e)
  {
    base.OnHandleCreated (e);
    int roxo = 0x37 | (0x00 << 8) | (0xB3 << 16), branco = 0xFFFFFF;
    _ = DwmSetWindowAttribute (Handle, 35, ref roxo, 4);
    _ = DwmSetWindowAttribute (Handle, 34, ref roxo, 4);
    _ = DwmSetWindowAttribute (Handle, 36, ref branco, 4);
  }

  protected override async void OnVisibleChanged (EventArgs e)
  {
    base.OnVisibleChanged (e);
    if (!Visible) { _vigilante.Observar (null); return; }
    if (_tela.CoreWebView2 is not null) { Atualizar (); return; }
    try
    {
      CoreWebView2EnvironmentOptions? op = null;
#if DEBUG
      op = new ("--remote-debugging-port=9333"); // só na versão de teste
#endif
      await _tela.EnsureCoreWebView2Async (await CoreWebView2Environment.CreateAsync (null, Path.Combine (_pasta, "navegador"), op));
    }
    catch (Exception x)
    {
      MessageBox.Show (this, "Não consegui abrir a tela: " + x.Message, "Minha Rede");
      return;
    }
    var w = _tela.CoreWebView2!;
    w.Settings.AreDevToolsEnabled = w.Settings.AreDefaultContextMenusEnabled = w.Settings.IsStatusBarEnabled = false;
    w.Settings.AreBrowserAcceleratorKeysEnabled = false;
    w.NewWindowRequested += (_, a) => a.Handled = true;
    // A tela é só a que vem dentro do programa: nenhuma outra página abre aqui.
    var abriu = false;
    w.NavigationStarting += (_, a) => { a.Cancel = abriu; abriu = true; };
    w.WebMessageReceived += (_, a) => Pedido (a.WebMessageAsJson);
    using var t = new StreamReader (typeof (Janela).Assembly.GetManifestResourceStream ("tela.html")!);
    w.NavigateToString (t.ReadToEnd ().Replace ("__NONCE__", Guid.NewGuid ().ToString ("N")));
  }

  private void Atualizar ()
  {
    var texto = "Minha Rede: " + _vigilante.Resumo ();
    _bandeja.Text = texto;
    var ic = _vigilante.Alerta () ? _alerta : _normal;
    if (_bandeja.Icon != ic) _bandeja.Icon = ic;
    if (_pronta && Visible)
      _tela.CoreWebView2.PostWebMessageAsJson (JsonSerializer.Serialize (_vigilante.Retrato (IniciaComWindows (), Escondido ()), Op));
  }

  private void Pedido (string json)
  {
    using var d = JsonDocument.Parse (json);
    string T (string k) => d.RootElement.TryGetProperty (k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString ()!.Trim () : "";
    string? Vazio (string k) => T (k) is { Length: > 0 } x ? x.Length > 60 ? x[..60] : x : null;
    var id = T ("id");
    switch (T ("a"))
    {
      case "pronto": _pronta = true; Atualizar (); break;
      case "verificar": _vigilante.VerificarJa (); break;
      case "estado" when Enum.TryParse<Estado> (T ("v"), out var e):
        _vigilante.Mexer (id, f => (f.Estado, f.AvisadoEm, f.FaltaAvisar) = (e, e == Estado.NaoConheco ? DateTime.Now : null, false));
        break;
      case "confirmar":
        foreach (var x in d.RootElement.GetProperty ("ids").EnumerateArray ()) _vigilante.Mexer (x.GetString ()!, f => f.Estado = Estado.Meu);
        break;
      case "salvar":
        _vigilante.Mexer (id, f =>
        {
          // Só guarda o que você mudou; o resto continua acompanhando o que o app descobre.
          if (T ("mudouNome") == "sim") f.Nome = Vazio ("nome");
          if (T ("mudouTipo") == "sim") f.Tipo = Vazio ("tipo");
          (f.Dono, f.Comodo) = (Vazio ("dono"), Vazio ("comodo"));
          if (f.Estado is Estado.Novo or Estado.NaoConheco) f.Estado = Estado.Meu;
        });
        break;
      case "juntar": _vigilante.Juntar (id, T ("com")); break;
      case "alarme": _vigilante.Mexer (id, f => (f.AlarmeEntrar, f.AlarmeSair) = (T ("entrar") == "sim", T ("sair") == "sim")); break;
      case "alarmeNovo": _vigilante.AlarmeNovo (T ("v") == "sim"); break;
      case "nomesRoteador": BeginInvoke (() =>
      {
        using var s = new SenhaRoteador (_vigilante.Roteador, _vigilante.EnderecoRoteador, r => { _vigilante.NomesDoRoteador (r); _vigilante.VerificarJa (); });
        s.ShowDialog (this);
        Atualizar ();
      }); break;
      case "senhaDecos": BeginInvoke (() =>
      {
        using var s = new SenhaDecos (_vigilante.Decos, _vigilante.EnderecosDecos, _vigilante.DosDecos);
        s.ShowDialog (this);
        Atualizar ();
      }); break;
      case "alarmeInternet": _vigilante.AlarmeInternet (T ("v") == "sim"); break;
      case "nomeSaida": _vigilante.NomearSaida (id, Vazio ("v")); break;
      case "nomeWan": _vigilante.NomearWan (id, Vazio ("v")); break;
      case "conta": _vigilante.Mexer (id, f => f.ContaPessoa = T ("v") == "sim"); break;
      case "pastaCopia" when Directory.Exists (_vigilante.PastaCopia): System.Diagnostics.Process.Start ("explorer.exe", $"\"{_vigilante.PastaCopia}\""); break;
      case "ouvirAlarme": Alarme.Tocar (new ("Teste do alarme", "É assim que eu vou avisar quando algo acontecer na rede."), Mostrar); break;
      case "observar": _vigilante.Observar (id); break;
      case "parar": _vigilante.Observar (null); break;
      case "roteador": _vigilante.TroqueiDeRoteador (); break;
      case "inicio":
        Gravar (T ("v") == "sim", Escondido () || !IniciaComWindows ());
        break;
      case "escondido":
        Gravar (true, T ("v") == "sim");
        break;
    }
  }

  /// <summary>Com --bandeja, ao ligar o PC abre só o ícone na área de notificação, sem janela.</summary>
  private void Gravar (bool iniciar, bool escondido)
  {
    using (var k = Registry.CurrentUser.CreateSubKey (ChaveInicio))
      if (iniciar) k.SetValue (NomeInicio, $"\"{Environment.ProcessPath}\"" + (escondido ? " --bandeja" : ""));
      else k.DeleteValue (NomeInicio, false);
    Atualizar ();
  }

  private static bool Escondido ()
  {
    using var k = Registry.CurrentUser.OpenSubKey (ChaveInicio);
    return k?.GetValue (NomeInicio) is string s && s.Contains ("--bandeja");
  }

  private static bool IniciaComWindows ()
  {
    using var k = Registry.CurrentUser.OpenSubKey (ChaveInicio);
    return k?.GetValue (NomeInicio) is string s && s.Contains (Environment.ProcessPath!, StringComparison.OrdinalIgnoreCase);
  }

  private void Mostrar ()
  {
    _esconder = false;
    Show ();
    if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
    Activate ();
  }

  private void Sair ()
  {
    _sair = true;
    _bandeja.Visible = false;
    Application.Exit ();
  }

  protected override void OnFormClosing (FormClosingEventArgs e)
  {
    if (!_sair && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide (); return; }
    _bandeja.Visible = false;
    base.OnFormClosing (e);
  }

  protected override void WndProc (ref Message m)
  {
    if (m.Msg == Program.MensagemMostrar && m.Msg != 0) Mostrar ();
    else if (m.Msg == Program.MensagemSair && m.Msg != 0) { Sair (); return; }
    base.WndProc (ref m);
  }

  private static Icon Icone (bool alerta)
  {
    using var b = new Bitmap (32, 32);
    using (var g = Graphics.FromImage (b))
    {
      g.SmoothingMode = SmoothingMode.AntiAlias;
      g.Clear (Color.FromArgb (0x62, 0, 0xEE));
      var agua = Color.FromArgb (0x03, 0xDA, 0xC5);
      using var c = new Pen (agua, 3.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
      g.DrawArc (c, 4, 6, 24, 24, 218, 104);
      g.DrawArc (c, 9.5f, 12.5f, 13, 13, 218, 104);
      using var p = new SolidBrush (agua);
      g.FillEllipse (p, 13, 21, 6, 6);
      if (alerta)
      {
        g.FillEllipse (Brushes.Red, 15, 15, 17, 17);
        using var f = new Font ("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel);
        g.DrawString ("!", f, Brushes.White, 20.5f, 16);
      }
    }
    return Icon.FromHandle (b.GetHicon ());
  }
}
