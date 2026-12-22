using System.Runtime.InteropServices;

namespace MinhaRede;

internal static class Program
{
  [DllImport ("user32.dll", CharSet = CharSet.Unicode)]
  private static extern int RegisterWindowMessage (string nome);

  [DllImport ("user32.dll")]
  private static extern bool PostMessage (IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

#if DEBUG
  private const string Nome = "MinhaRede.Teste"; // roda ao lado do app instalado
#else
  private const string Nome = "MinhaRede";
#endif

  internal static readonly int MensagemMostrar = RegisterWindowMessage (Nome + ".Mostrar");
  internal static readonly int MensagemSair = RegisterWindowMessage (Nome + ".Sair");

  [STAThread]
  private static void Main (string[] args)
  {
    using var unico = new Mutex (true, Nome + ".Unico", out var primeiro);
    var sair = args.Contains ("--sair");
    if (!primeiro)
    {
      PostMessage (0xFFFF, sair ? MensagemSair : MensagemMostrar, IntPtr.Zero, IntPtr.Zero);
      return;
    }
    if (sair) return;
    ApplicationConfiguration.Initialize ();
    var i = Array.IndexOf (args, "--dados"); // outra pasta de dados, para testes
    var pasta = i >= 0 && i + 1 < args.Length ? args[i + 1]
        : Path.Combine (Environment.GetFolderPath (Environment.SpecialFolder.ApplicationData), "MinhaRede");
    Application.Run (new Janela (pasta, i >= 0 ? Path.Combine (pasta, "copia") : Copia.PastaPessoal (), args.Contains ("--bandeja")));
  }
}
