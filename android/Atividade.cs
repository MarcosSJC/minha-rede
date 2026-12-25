using System.Text.Json;
using System.Text.Json.Nodes;
using Android.Content;
using Android.Graphics;
using Android.Net.Wifi;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Webkit;
using Android.Widget;
using Java.Interop;
using AlertDialog = Android.App.AlertDialog;

namespace MinhaRede;

/// <summary>A mesma tela do PC, dentro de um WebView. A vigilância continua enquanto o app estiver aberto ou em segundo plano.</summary>
[Activity (Label = "Minha Rede", MainLauncher = true, Theme = "@android:style/Theme.Material.Light.NoActionBar",
    ConfigurationChanges = global::Android.Content.PM.ConfigChanges.Orientation | global::Android.Content.PM.ConfigChanges.ScreenSize | global::Android.Content.PM.ConfigChanges.ScreenLayout | global::Android.Content.PM.ConfigChanges.UiMode,
    LaunchMode = global::Android.Content.PM.LaunchMode.SingleTask)]
public sealed class Atividade : Activity
{
  private static Vigilante? _vigilante;
  private static Sincronia? _sinc;
  private static int _trocando;

  /// <summary>Conversa com o PC agora (se já não estiver conversando).</summary>
  internal static void Trocar (Action? depois = null)
  {
    if (_sinc is not { } s || _vigilante is not { } v || Interlocked.Exchange (ref _trocando, 1) != 0) return;
    Task.Run (() =>
    {
      try { s.Trocar (v.IpsDeComputadores ()); }
      finally { _trocando = 0; }
      _atual?.Atualizar ();
      depois?.Invoke ();
    });
  }
  private static readonly Lock _criar = new ();

  /// <summary>Um vigia só por processo: a tela e a ronda em segundo plano usam o mesmo.</summary>
  internal static Vigilante Garantir (Context c)
  {
    lock (_criar)
    {
      if (_vigilante is not null) return _vigilante;
      var app = c.ApplicationContext!;
      var wifi = (WifiManager?)app.GetSystemService (WifiService);
      _multicast = wifi?.CreateMulticastLock ("minharede");
      _multicast?.SetReferenceCounted (false);
      _multicast?.Acquire ();
      _vigilante = new Vigilante (new Arquivos (Pasta (app)), new Copia (null));
      // Com o PC por perto, ele é quem vigia (enxerga mais e fica sempre ligado): o celular só mostra a mesma tela.
      // Sem o PC, o celular vigia sozinho e depois conta ao PC o que viu.
      _vigilante.Ativo = () => (_naTela || DateTime.Now < Ronda.Ate) && _sinc?.PcPerto != true;
      _vigilante.Mudou += () => _atual?.Atualizar ();
      _vigilante.Avisar += a => Notificar (app, a);
      _vigilante.Iniciar ();
      // Leva ao PC o que você mudou aqui e traz o que mudou lá: logo depois de cada edição e a cada volta pela rede.
      _sinc = new Sincronia (Pasta (app), _vigilante);
      _sinc.Chegou += a => Notificar (app, a); // o PC viu e avisou: o celular avisa também
      _vigilante.Editou += () => Trocar ();
      _vigilante.Verificou += () => Trocar ();
      // Com a tela aberta, pergunta ao PC a cada 20 segundos.
      new Thread (() => { while (true) { if (_naTela) Trocar (); Thread.Sleep (20000); } }) { IsBackground = true, Name = "Conversa" }.Start ();
      return _vigilante;
    }
  }
  private static WifiManager.MulticastLock? _multicast;
  private static readonly JsonSerializerOptions Op = new (JsonSerializerDefaults.Web);
  private WebView? _tela;
  private bool _pronta;
  private static Atividade? _atual;
  private static volatile bool _naTela;
  private static int _aviso = 100;

  internal static string Pasta (Context c) => (c.GetExternalFilesDir (null) ?? c.FilesDir!).AbsolutePath;

  protected override void OnCreate (Bundle? estado)
  {
    base.OnCreate (estado);
    _atual = this;
    Window!.SetStatusBarColor (Color.ParseColor ("#3700B3"));
    Window.SetNavigationBarColor (Color.ParseColor ("#4A5262"));

    var fundo = new FrameLayout (this);
    fundo.SetBackgroundColor (Color.ParseColor ("#4A5262")); // cinza escuro atrás dos botões do Android, embaixo
    var faixa = new View (this);
    faixa.SetBackgroundColor (Color.ParseColor ("#3700B3"));
    _tela = new WebView (this);
    _tela.SetBackgroundColor (Color.ParseColor (Tema.Escuro (Pasta (this)) ? "#141926" : "#F3F7FC"));
    fundo.AddView (_tela, new FrameLayout.LayoutParams (ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
    fundo.AddView (faixa, new FrameLayout.LayoutParams (ViewGroup.LayoutParams.MatchParent, 0));
    fundo.SetOnApplyWindowInsetsListener (new Margens (faixa, _tela));
    SetContentView (fundo);
    // Barra de cima roxa e de baixo cinza escuro, as duas com letras e botões brancos.
    Window.InsetsController?.SetSystemBarsAppearance (0, (int)(WindowInsetsControllerAppearance.LightNavigationBars | WindowInsetsControllerAppearance.LightStatusBars));

    var s = _tela.Settings;
    s.JavaScriptEnabled = true;
    s.AllowFileAccess = s.AllowContentAccess = false;
    s.TextZoom = 100;
    _tela.SetWebViewClient (new SoEstaTela ());
    _tela.AddJavascriptInterface (new Ponte (this), "Ponte");
#if DEBUG
    WebView.SetWebContentsDebuggingEnabled (true);
#endif

    Garantir (this);
    Ronda.Agendar (this);
    if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
      OnBackInvokedDispatcher.RegisterOnBackInvokedCallback (0, new Voltar (this));
    if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu) RequestPermissions (["android.permission.POST_NOTIFICATIONS"], 1);

    using var t = new StreamReader (typeof (Atividade).Assembly.GetManifestResourceStream ("tela.html")!);
    var nonce = Guid.NewGuid ().ToString ("N");
    var html = Tema.Vestir (t.ReadToEnd (), Pasta (this)).Replace ("__NONCE__", nonce);
    // A tela foi feita para o WebView2 do Windows: aqui a conversa passa pela "Ponte".
    var ponte = $"<script nonce=\"{nonce}\">window.chrome={{webview:{{postMessage:o=>Ponte.manda(JSON.stringify(o)),addEventListener:(t,f)=>{{window.__recebe=d=>f({{data:d}})}}}}}};document.documentElement.classList.add('celular')</script>";
    var i = html.IndexOf ("<script nonce", StringComparison.Ordinal);
    html = html[..i] + ponte + html[i..];
    html = html.Replace ("<meta charset=\"utf-8\">", "<meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1,viewport-fit=cover\">");
    _tela.LoadDataWithBaseURL ("https://minharede.local/", html, "text/html", "utf-8", null);
  }

  protected override void OnResume ()
  {
    base.OnResume ();
    _atual = this;
    _naTela = true;
    _vigilante?.VerificarJa ();
    Atualizar ();
  }

  protected override void OnPause ()
  {
    _naTela = false;
    base.OnPause ();
  }

  protected override void OnDestroy ()
  {
    if (_atual == this) _atual = null;
    base.OnDestroy ();
  }

  /// <summary>Android 13+: o "voltar" só chega por aqui. Fecha o quadro aberto; na tela principal, deixa o app em segundo plano.</summary>
  private sealed class Voltar (Atividade a) : Java.Lang.Object, global::Android.Window.IOnBackInvokedCallback
  {
    public void OnBackInvoked () => a.OnBackPressed ();
  }

  public override void OnBackPressed ()
  {
    _tela?.EvaluateJavascript ("(()=>{const x=document.querySelector('#painel:not([hidden]) .x');if(x){x.click();return 1}return 0})()", new Resposta (r =>
    {
      if (r != "1") MoveTaskToBack (true);
    }));
  }

  /// <summary>A tela fica entre a barra de cima (roxa, com o relógio) e a de baixo (clara).</summary>
  private sealed class Margens (View faixa, View tela) : Java.Lang.Object, View.IOnApplyWindowInsetsListener
  {
    public WindowInsets OnApplyWindowInsets (View v, WindowInsets i)
    {
      var b = i.GetInsets (WindowInsets.Type.SystemBars () | WindowInsets.Type.DisplayCutout ());
      // Faixa roxa atrás do relógio e da bateria (letras brancas); a tela começa logo abaixo dela.
      faixa.LayoutParameters = new FrameLayout.LayoutParams (ViewGroup.LayoutParams.MatchParent, b.Top);
      var t = (FrameLayout.LayoutParams)tela.LayoutParameters!;
      t.SetMargins (b.Left, b.Top, b.Right, b.Bottom);
      tela.LayoutParameters = t;
      return WindowInsets.Consumed!;
    }
  }

  private sealed class Resposta (Action<string?> faz) : Java.Lang.Object, IValueCallback
  {
    public void OnReceiveValue (Java.Lang.Object? valor) => faz (valor?.ToString ());
  }

  private sealed class SoEstaTela : WebViewClient
  {
    // Nenhuma outra página abre aqui dentro.
    public override bool ShouldOverrideUrlLoading (WebView? view, IWebResourceRequest? request) => true;
  }

  private sealed class Ponte (Atividade a) : Java.Lang.Object
  {
    [JavascriptInterface]
    [Export ("manda")]
    public void Manda (string json) => a.RunOnUiThread (() => a.Pedido (json));
  }

  private void Atualizar ()
  {
    if (!_pronta || _vigilante is null || _tela is null) return;
    var meu = JsonSerializer.SerializeToNode (_vigilante.Retrato (false, false), Op)!;
    var n = _sinc is { PcPerto: true, Tela: { } t } ? JsonNode.Parse (t.GetRawText ())! : meu;
    if (n != meu)
    {
      // A tela é a do PC: "este celular" é este aqui, não o PC; e o "Descobrir qual é" roda aqui.
      var eu = Rede.MacsDestePc ();
      foreach (var f in n["fichas"]!.AsArray ())
        f!["eu"] = f["macs"]!.AsArray ().Any (m => eu.Contains (m!.GetValue<string> ()));
      n["observando"] = meu["observando"]?.DeepClone ();
      n["pc"] = true;
    }
    n["celular"] = true;
    var js = "window.__recebe&&__recebe(" + n.ToJsonString () + ")";
    RunOnUiThread (() => _tela?.EvaluateJavascript (js, null));
  }

  private void Pedido (string json)
  {
    var v = _vigilante!;
    using var d = JsonDocument.Parse (json);
    string T (string k) => d.RootElement.TryGetProperty (k, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString ()!.Trim () : "";
    string? Vazio (string k) => T (k) is { Length: > 0 } x ? x.Length > 60 ? x[..60] : x : null;
    var id = T ("id");
    switch (T ("a"))
    {
      case "pronto": _pronta = true; Atualizar (); break;
      case "verificar": v.VerificarJa (); break;
      case "estado" when Enum.TryParse<Estado> (T ("v"), out var e):
        v.Mexer (id, f => (f.Estado, f.AvisadoEm, f.FaltaAvisar) = (e, e == Estado.NaoConheco ? DateTime.Now : null, false));
        break;
      case "confirmar":
        foreach (var x in d.RootElement.GetProperty ("ids").EnumerateArray ()) v.Mexer (x.GetString ()!, f => f.Estado = Estado.Meu);
        break;
      case "salvar":
        v.Mexer (id, f =>
        {
          if (T ("mudouNome") == "sim") f.Nome = Vazio ("nome");
          if (T ("mudouTipo") == "sim") f.Tipo = Vazio ("tipo");
          (f.Dono, f.Comodo) = (Vazio ("dono"), Vazio ("comodo"));
          if (f.Estado is Estado.Novo or Estado.NaoConheco) f.Estado = Estado.Meu;
        });
        break;
      case "juntar": v.Juntar (id, T ("com")); break;
      case "alarme": v.Mexer (id, f => (f.AlarmeEntrar, f.AlarmeSair) = (T ("entrar") == "sim", T ("sair") == "sim")); break;
      case "alarmeNovo": v.AlarmeNovo (T ("v") == "sim"); break;
      case "alarmeInternet": v.AlarmeInternet (T ("v") == "sim"); break;
      case "nomeSaida": v.NomearSaida (id, Vazio ("v")); break;
      case "nomeWan": v.NomearWan (id, Vazio ("v")); break;
      case "conta": v.Mexer (id, f => f.ContaPessoa = T ("v") == "sim"); break;
      case "ouvirAlarme": Notificar (this, new ("Teste do alarme", "É assim que eu vou avisar quando algo acontecer na rede.")); break;
      case "cortar" when _sinc is { } sc: // quem fala com o roteador é o PC
        sc.Pedir (T ("mac"), T ("v") == "sim");
        Task.Run (async () => { foreach (var s in new[] { 0, 3, 4, 5, 8 }) { await Task.Delay (s * 1000); Trocar (); } });
        break;
      case "observar": v.Observar (id); break;
      case "parar": v.Observar (null); break;
      case "roteador": v.TroqueiDeRoteador (); break;
      case "nomesRoteador": SenhaRoteador (); break;
      case "senhaDecos": SenhaDecos (); break;
      case "escuro":
        Tema.Gravar (Pasta (this), T ("v") == "sim");
        _tela?.SetBackgroundColor (Color.ParseColor (T ("v") == "sim" ? "#141926" : "#F3F7FC"));
        break;
    }
  }

  // ---------- Senhas: digitadas numa janela do próprio Android, nunca na página ----------
  private EditText Campo (string dica, bool senha, string? texto = null)
  {
    var c = new EditText (this) { Hint = dica, Text = texto };
    c.InputType = senha ? InputTypes.ClassText | InputTypes.TextVariationPassword : InputTypes.ClassText;
    c.SetSingleLine (true);
    return c;
  }

  private (AlertDialog Janela, TextView Estado, LinearLayout Corpo) Janela (string titulo, string texto, string estado)
  {
    var corpo = new LinearLayout (this) { Orientation = Orientation.Vertical };
    var dp = Resources!.DisplayMetrics!.Density;
    corpo.SetPadding ((int)(22 * dp), (int)(8 * dp), (int)(22 * dp), 0);
    corpo.AddView (new TextView (this) { Text = texto, TextSize = 15 });
    var est = new TextView (this) { Text = estado, TextSize = 14 };
    est.SetTextColor (Color.ParseColor ("#4A5868"));
    est.SetPadding (0, (int)(10 * dp), 0, 0);
    var j = new AlertDialog.Builder (this).SetTitle (titulo)!.SetView (corpo)!
        .SetPositiveButton ("Conectar", (IDialogInterfaceOnClickListener?)null)!.SetNegativeButton ("Fechar", (IDialogInterfaceOnClickListener?)null)!.Create ()!;
    return (j, est, corpo);
  }

  private void SenhaDecos ()
  {
    var v = _vigilante!;
    var (j, est, corpo) = Janela ("Senha dos Decos",
        "Digite a senha dos Decos. Normalmente é a senha da sua conta TP-Link, a mesma do aplicativo Deco. O app só lê se cada aparelho está no cabo ou no Wi-Fi e em qual Deco, não muda nada. A senha fica cifrada neste celular.",
        v.Decos.Erro ?? (v.Decos.Configurado ? "Senha já guardada. Digite outra só se ela mudou." : "Se errar, eu não tento de novo sozinho, para o Deco não bloquear."));
    var senha = Campo ("Senha", true);
    corpo.AddView (senha);
    corpo.AddView (est);
    j.Show ();
    j.GetButton ((int)DialogButtonType.Positive)!.Click += async (_, _) =>
    {
      if (senha.Text is not { Length: > 0 } s) { est.Text = "Digite a senha."; return; }
      senha.Text = "";
      est.SetTextColor (Color.ParseColor ("#4A5868"));
      est.Text = "Lendo os Decos… (leva uns 30 segundos)";
      try
      {
        var (r, _) = await Task.Run (() => v.Decos.Conectar (v.EnderecosDecos (), s));
        v.DosDecos (r);
        est.SetTextColor (Color.ParseColor ("#0B7A3B"));
        est.Text = $"Pronto! Os Decos mostraram {r.Clientes.Count} aparelhos. Daqui em diante eu faço isso sozinho.";
      }
      catch (Exception x) when (x is ErroRoteador or IOException or System.Security.Cryptography.CryptographicException)
      {
        est.SetTextColor (Color.ParseColor ("#C62828"));
        est.Text = x.Message;
      }
      Atualizar ();
    };
  }

  private void SenhaRoteador ()
  {
    var v = _vigilante!;
    var (j, est, corpo) = Janela ("Senha do roteador (ER605)",
        "Digite o usuário e a senha da página do roteador. Aqui o app só lê a lista de nomes, não muda nada. A senha fica cifrada neste celular.",
        v.Roteador.Erro ?? (v.Roteador.Configurado ? "Senha já guardada. Digite outra só se ela mudou." : ""));
    var usuario = Campo ("Usuário", false, v.Roteador.Usuario ?? "admin");
    var senha = Campo ("Senha", true);
    corpo.AddView (usuario);
    corpo.AddView (senha);
    corpo.AddView (est);
    j.Show ();
    j.GetButton ((int)DialogButtonType.Positive)!.Click += async (_, _) =>
    {
      var (u, s) = (usuario.Text?.Trim () ?? "", senha.Text ?? "");
      if (u == "" || s == "") { est.Text = "Preencha o usuário e a senha."; return; }
      senha.Text = "";
      est.SetTextColor (Color.ParseColor ("#4A5868"));
      est.Text = "Lendo a lista do roteador…";
      try
      {
        var r = await Task.Run (() => v.Roteador.Conectar (v.EnderecoRoteador () ?? throw new ErroRoteador ("O celular não está na rede de casa."), u, s));
        v.NomesDoRoteador (r);
        v.VerificarJa ();
        est.SetTextColor (Color.ParseColor ("#0B7A3B"));
        est.Text = $"Pronto! Li {r.Count} nomes. Daqui em diante eu faço isso sozinho.";
      }
      catch (Exception x) when (x is ErroRoteador or IOException or System.Security.Cryptography.CryptographicException)
      {
        est.SetTextColor (Color.ParseColor ("#C62828"));
        est.Text = x.Message;
      }
      Atualizar ();
    };
  }

  // ---------- Avisos ----------
  private static void Notificar (Context c, Aviso a)
  {
    var nm = (NotificationManager)c.GetSystemService (NotificationService)!;
    if (nm.GetNotificationChannel ("avisos") is null)
      nm.CreateNotificationChannel (new NotificationChannel ("avisos", "Avisos da rede", NotificationImportance.High) { Description = "Aparelho novo, chegadas, saídas e quedas da internet" });
    var abrir = PendingIntent.GetActivity (c, 0, new Intent (c, typeof (Atividade)), PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
    var n = new Notification.Builder (c, "avisos").SetSmallIcon (Resource.Mipmap.appicon)!.SetContentTitle (a.Titulo)!.SetContentText (a.Texto)!
        .SetStyle (new Notification.BigTextStyle ().BigText (a.Texto))!.SetContentIntent (abrir)!.SetAutoCancel (true)!.SetColor (Color.ParseColor ("#6200EE"))!.Build ()!;
    nm.Notify (Interlocked.Increment (ref _aviso), n);
  }
}
