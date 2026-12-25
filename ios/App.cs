using System.Text.Json;
using System.Text.Json.Nodes;
using CoreGraphics;
using Foundation;
using UIKit;
using UniformTypeIdentifiers;
using UserNotifications;
using WebKit;

namespace MinhaRede;

internal static class Programa
{
  private static void Main (string[] args) => UIApplication.Main (args, null, typeof (App));
}

[Register ("App")]
public sealed class App : UIApplicationDelegate
{
  public override bool FinishedLaunching (UIApplication application, NSDictionary? launchOptions) => true;
}

[Register ("Cena")]
public sealed class Cena : UIResponder, IUIWindowSceneDelegate
{
  private Tela? _tela;

  [Export ("window")]
  public UIWindow? Window { get; set; }

  [Export ("scene:willConnectToSession:options:")]
  public void WillConnect (UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
  {
    if (scene is not UIWindowScene s) return;
    Window = new UIWindow (s) { RootViewController = _tela = new Tela () };
    Window.MakeKeyAndVisible ();
  }

  [Export ("sceneDidBecomeActive:")]
  public void DidBecomeActive (UIScene scene) => _tela?.Abriu ();

  [Export ("sceneDidEnterBackground:")]
  public void DidEnterBackground (UIScene scene) => _tela?.Fechou ();
}

/// <summary>
///     A mesma tela do PC, dentro de um WKWebView. Primeira versão: o iPhone só mostra o que o PC vê e leva para ele o
///     que você mudar. O iOS não deixa um app vigiar a rede fechado, então quem vigia e avisa é o PC.
/// </summary>
public sealed class Tela : UIViewController, IWKScriptMessageHandler, IWKNavigationDelegate, IUNUserNotificationCenterDelegate
{
  private static readonly JsonSerializerOptions Op = new (JsonSerializerDefaults.Web);
  private static readonly UIColor Roxo = Cor (0x3700B3), Cinza = Cor (0x4A5262), Claro = Cor (0xF3F7FC), Noite = Cor (0x141926);
  private readonly string _pasta = Path.Combine (NSFileManager.DefaultManager.GetUrls (NSSearchPathDirectory.ApplicationSupportDirectory, NSSearchPathDomain.User)[0].Path!, "MinhaRede");
  private readonly AutoResetEvent _ja = new (false);
  private Vigilante _vigilante = null!;
  private Sincronia _sinc = null!;
  private WKWebView _web = null!;
  private volatile bool _naTela, _trocando, _tentou;
  private bool _pronta, _perguntou;

  private static UIColor Cor (int c) => UIColor.FromRGB ((byte)(c >> 16), (byte)(c >> 8), (byte)c);
  private string Chave => Path.Combine (_pasta, "sync.key");

  public override UIStatusBarStyle PreferredStatusBarStyle () => UIStatusBarStyle.LightContent;

  public override void ViewDidLoad ()
  {
    base.ViewDidLoad ();
    Directory.CreateDirectory (_pasta);
    // A chave do PC não vai para a cópia do iCloud.
    NSUrl.FromFilename (_pasta).SetResource (NSUrl.IsExcludedFromBackupKey, NSNumber.FromBoolean (true));

    _vigilante = new Vigilante (new Arquivos (_pasta), new Copia (null)); // sem Iniciar(): aqui não há vigilância
    _sinc = new Sincronia (_pasta, _vigilante);
    _vigilante.Mudou += Atualizar;
    _vigilante.Editou += () => _ja.Set ();
    _sinc.Chegou += Notificar;
    UNUserNotificationCenter.Current.Delegate = this;

    Montar ();
    new Thread (Conversar) { IsBackground = true, Name = "Conversa" }.Start ();
  }

  private void Montar ()
  {
    View!.BackgroundColor = Roxo; // atrás do relógio e da bateria
    var rodape = new UIView { BackgroundColor = Cinza, TranslatesAutoresizingMaskIntoConstraints = false };
    var cfg = new WKWebViewConfiguration ();
    cfg.UserContentController.AddScriptMessageHandler (this, "ponte");
    _web = new WKWebView (CGRect.Empty, cfg) { NavigationDelegate = this, TranslatesAutoresizingMaskIntoConstraints = false, Opaque = false };
    _web.ScrollView.ContentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentBehavior.Never;
    Fundo ();
#if DEBUG
    _web.Inspectable = true;
#endif
    View.AddSubviews (rodape, _web);
    var g = View.SafeAreaLayoutGuide;
    NSLayoutConstraint.ActivateConstraints ([
      _web.TopAnchor.ConstraintEqualTo (g.TopAnchor), _web.BottomAnchor.ConstraintEqualTo (g.BottomAnchor),
      _web.LeadingAnchor.ConstraintEqualTo (g.LeadingAnchor), _web.TrailingAnchor.ConstraintEqualTo (g.TrailingAnchor),
      rodape.TopAnchor.ConstraintEqualTo (g.BottomAnchor), rodape.BottomAnchor.ConstraintEqualTo (View.BottomAnchor),
      rodape.LeadingAnchor.ConstraintEqualTo (View.LeadingAnchor), rodape.TrailingAnchor.ConstraintEqualTo (View.TrailingAnchor)
    ]);

    using var t = new StreamReader (typeof (Tela).Assembly.GetManifestResourceStream ("tela.html")!);
    var nonce = Guid.NewGuid ().ToString ("N");
    var html = Tema.Vestir (t.ReadToEnd (), _pasta).Replace ("__NONCE__", nonce);
    // A tela foi feita para o WebView2 do Windows: aqui a conversa passa pela "ponte" do WebKit.
    var ponte = $"<style>body{{-webkit-user-select:none;-webkit-touch-callout:none}}input{{-webkit-user-select:text}}</style><script nonce=\"{nonce}\">window.chrome={{webview:{{postMessage:o=>webkit.messageHandlers.ponte.postMessage(JSON.stringify(o)),addEventListener:(t,f)=>{{window.__recebe=d=>f({{data:d}})}}}}}};document.documentElement.classList.add('celular')</script>";
    var i = html.IndexOf ("<script nonce", StringComparison.Ordinal);
    html = html[..i] + ponte + html[i..];
    html = html.Replace ("<meta charset=\"utf-8\">", "<meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1,maximum-scale=1\">");
    _web.LoadHtmlString (html, new NSUrl ("https://minharede.local/"));
  }

  private void Fundo ()
  {
    var c = Tema.Escuro (_pasta) ? Noite : Claro;
    (_web.BackgroundColor, _web.ScrollView.BackgroundColor) = (c, c);
  }

  // Nenhuma outra página abre aqui dentro.
  [Export ("webView:decidePolicyForNavigationAction:decisionHandler:")]
  public void DecidePolicy (WKWebView webView, WKNavigationAction navigationAction, Action<WKNavigationActionPolicy> decisionHandler) =>
      decisionHandler (navigationAction.NavigationType == WKNavigationType.Other ? WKNavigationActionPolicy.Allow : WKNavigationActionPolicy.Cancel);

  // O iOS pode encerrar a página com o app parado: monta de novo.
  [Export ("webViewWebContentProcessDidTerminate:")]
  public void ContentProcessDidTerminate (WKWebView webView)
  {
    _pronta = false;
    webView.RemoveFromSuperview ();
    Montar ();
  }

  internal void Abriu ()
  {
    _naTela = true;
    if (!_sinc.Pronta && !_perguntou) { _perguntou = true; PedirChave (); }
    _ja.Set ();
    Atualizar ();
  }

  internal void Fechou () => _naTela = false;

  // ---------- Conversa com o PC ----------
  /// <summary>Com o app aberto, pergunta ao PC a cada 20 segundos; enquanto não acha, tenta a cada 8.</summary>
  private void Conversar ()
  {
    while (true)
    {
      if (_naTela && _sinc.Pronta)
      {
        _trocando = true;
        try { _sinc.Trocar (Rede.AcharPcs ()); }
        catch (Exception e) { try { File.AppendAllText (Path.Combine (_pasta, "erros.txt"), $"{DateTime.Now:s} {e}\n"); } catch (IOException) { } }
        (_trocando, _tentou) = (false, true);
      }
      Atualizar ();
      _ja.WaitOne (_sinc.PcPerto || !_sinc.Pronta ? 20000 : 8000);
    }
  }

  private void Atualizar () => InvokeOnMainThread (() =>
  {
    if (!_pronta) return;
    var pc = _sinc.PcPerto;
    var n = _sinc.Tela is { } t ? JsonNode.Parse (t.GetRawText ())! : JsonSerializer.SerializeToNode (_vigilante.Retrato (false, false), Op)!;
    // "Este celular" é este iPhone, não o PC. O iOS não diz o próprio MAC: vale o endereço no Wi-Fi.
    var ip = Rede.MeuIp ()?.ToString ();
    foreach (var f in n["fichas"]!.AsArray ()) f!["eu"] = pc && ip is not null && f["ip"]?.GetValue<string> () == ip;
    n["observando"] = null;
    n["pc"] = pc;
    if (!pc)
    {
      // Sem o PC, o que aparece é antigo, e a tela diz isso.
      n["situacao"] = _tentou || !_sinc.Pronta ? "falhou" : "procurando";
      n["ultima"] = _sinc.Tela is null ? null : JsonValue.Create (_sinc.QuandoTela);
      n["verificando"] = _trocando;
    }
    (n["celular"], n["iphone"], n["chave"]) = (true, true, _sinc.Pronta);
    _web.EvaluateJavaScript ("window.__recebe&&__recebe(" + n.ToJsonString () + ");0", null!);
  });

  // ---------- Chave ----------
  /// <summary>A chave é o arquivo sync.key do PC. Só quem escolhe o arquivo é o dono; ela não vem dentro do app.</summary>
  private void PedirChave ()
  {
    var a = UIAlertController.Create ("Ligar ao PC", "O PC só mostra a rede a quem tem a chave dele. Ela é o arquivo sync.key, da pasta %APPDATA%\\MinhaRede do PC. Passe esse arquivo para o iPhone e escolha aqui.", UIAlertControllerStyle.Alert);
    a.AddAction (UIAlertAction.Create ("Escolher o arquivo", UIAlertActionStyle.Default, _ =>
    {
      var p = new UIDocumentPickerViewController ([UTTypes.Item], true);
      p.DidPickDocumentAtUrls += (_, e) =>
      {
        if (e.Urls is not [var u, ..]) return;
        var acesso = u.StartAccessingSecurityScopedResource ();
        try { GuardarChave (File.ReadAllText (u.Path!)); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dizer ("Não consegui ler", "O iPhone não deixou abrir esse arquivo."); }
        finally { if (acesso) u.StopAccessingSecurityScopedResource (); }
      };
      PresentViewController (p, true, null);
    }));
    a.AddAction (UIAlertAction.Create ("Colar a chave copiada", UIAlertActionStyle.Default, _ => GuardarChave (UIPasteboard.General.String ?? "")));
    a.AddAction (UIAlertAction.Create ("Agora não", UIAlertActionStyle.Cancel, null));
    PresentViewController (a, true, null);
  }

  private void GuardarChave (string texto)
  {
    var b = new byte[256];
    if (!Convert.TryFromBase64String (texto.Trim (), b, out var n) || n < 48) { Dizer ("Não é a chave", "Isso não parece ser o arquivo sync.key do PC."); return; }
    File.WriteAllText (Chave, texto.Trim ());
    _tentou = false;
    UNUserNotificationCenter.Current.RequestAuthorization (UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound, (_, _) => { });
    _ja.Set ();
    Atualizar ();
  }

  private void Dizer (string titulo, string texto)
  {
    var a = UIAlertController.Create (titulo, texto, UIAlertControllerStyle.Alert);
    a.AddAction (UIAlertAction.Create ("Entendi", UIAlertActionStyle.Default, null));
    PresentViewController (a, true, null);
  }

  // ---------- Pedidos da tela ----------
  [Export ("userContentController:didReceiveScriptMessage:")]
  public void DidReceiveScriptMessage (WKUserContentController userContentController, WKScriptMessage message)
  {
    var v = _vigilante;
    using var d = JsonDocument.Parse (message.Body.ToString ()!);
    string T (string k) => d.RootElement.TryGetProperty (k, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString ()!.Trim () : "";
    string? Vazio (string k) => T (k) is { Length: > 0 } x ? x.Length > 60 ? x[..60] : x : null;
    var id = T ("id");
    switch (T ("a"))
    {
      case "pronto": _pronta = true; Atualizar (); break;
      case "verificar": if (_sinc.Pronta) _ja.Set (); else PedirChave (); break;
      case "chavePc": PedirChave (); break;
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
      case "alarme": v.Mexer (id, f => (f.AlarmeEntrar, f.AlarmeSair) = (T ("entrar") == "sim", T ("sair") == "sim")); break;
      case "conta": v.Mexer (id, f => f.ContaPessoa = T ("v") == "sim"); break;
      case "ouvirAlarme": Notificar (new ("Teste do alarme", "É assim que eu aviso, com o app aberto, o que o PC viu.")); break;
      case "cortar": // quem fala com o roteador é o PC
        _sinc.Pedir (T ("mac"), T ("v") == "sim");
        Task.Run (async () => { foreach (var s in new[] { 0, 3, 4, 5, 8 }) { await Task.Delay (s * 1000); _ja.Set (); } });
        break;
      case "escuro": Tema.Gravar (_pasta, T ("v") == "sim"); Fundo (); break;
      case "juntar" or "alarmeNovo" or "alarmeInternet" or "nomeSaida" or "nomeWan" or "observar" or "roteador" or "nomesRoteador" or "senhaDecos":
        Dizer ("Só no PC, por enquanto", "Nesta primeira versão do iPhone, isso se faz no Minha Rede do PC.");
        Atualizar ();
        break;
    }
  }

  // ---------- Avisos ----------
  private void Notificar (Aviso a)
  {
    var c = new UNMutableNotificationContent { Title = a.Titulo, Body = a.Texto, Sound = UNNotificationSound.Default };
    UNUserNotificationCenter.Current.AddNotificationRequest (UNNotificationRequest.FromIdentifier (Guid.NewGuid ().ToString (), c, null), null);
  }

  // Sem isto o iOS esconde o aviso quando o app está aberto.
  [Export ("userNotificationCenter:willPresentNotification:withCompletionHandler:")]
  public void WillPresentNotification (UNUserNotificationCenter center, UNNotification notification, Action<UNNotificationPresentationOptions> completionHandler) =>
      completionHandler (UNNotificationPresentationOptions.Banner | UNNotificationPresentationOptions.Sound);
}
