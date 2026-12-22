using System.Media;

namespace MinhaRede;

/// <summary>Quadro de alarme no canto da tela, com som. Fica até você fechar e não depende das notificações do Windows.</summary>
internal sealed class Alarme : Form
{
  private static readonly List<Alarme> Abertos = [];
  private static SoundPlayer? _som;

  protected override bool ShowWithoutActivation => true;

  protected override CreateParams CreateParams
  {
    get
    {
      var c = base.CreateParams;
      c.ExStyle |= 0x08000000 | 0x00000008 | 0x00000080; // não rouba o teclado, fica por cima, fora do Alt+Tab
      return c;
    }
  }

  private Alarme (Aviso a, Action ver)
  {
    var e = DeviceDpi / 96f;
    int P (float n) => (int)(n * e);
    var roxo = Color.FromArgb (0x37, 0, 0xB3);
    AutoScaleMode = AutoScaleMode.None;
    FormBorderStyle = FormBorderStyle.None;
    ShowInTaskbar = false;
    StartPosition = FormStartPosition.Manual;
    BackColor = roxo; // vira a borda de 1 ponto
    ClientSize = new Size (P (390), P (152));
    Text = "Minha Rede: " + a.Titulo;

    var fundo = new Panel { Bounds = new Rectangle (P (1), P (28), P (388), P (123)), BackColor = Color.White };
    var faixa = new Label { Text = $"Minha Rede, {DateTime.Now:HH\\hmm}", Bounds = new Rectangle (P (12), 0, P (366), P (28)), BackColor = roxo,
        ForeColor = Color.White, Font = new Font ("Segoe UI", 9.5f), TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
    var titulo = new Label { Text = a.Titulo, Bounds = new Rectangle (P (12), P (8), P (364), P (26)), Font = new Font ("Segoe UI Semibold", 12.5f),
        ForeColor = roxo, AutoEllipsis = true, UseMnemonic = false };
    var texto = new Label { Text = a.Texto, Bounds = new Rectangle (P (12), P (35), P (364), P (42)), Font = new Font ("Segoe UI", 10),
        ForeColor = Color.FromArgb (0x21, 0x21, 0x21), AutoEllipsis = true, UseMnemonic = false };
    Button B (string t, int x, Color cor, Color letra)
    {
      var b = new Button { Text = t, Bounds = new Rectangle (P (x), P (82), P (100), P (31)), FlatStyle = FlatStyle.Flat, BackColor = cor, ForeColor = letra, Font = new Font ("Segoe UI Semibold", 10) };
      b.FlatAppearance.BorderSize = 0;
      return b;
    }
    var abrir = B ("Ver", 168, Color.FromArgb (0x03, 0xDA, 0xC5), Color.Black);
    var fechar = B ("Fechar", 276, Color.FromArgb (0x62, 0, 0xEE), Color.White);
    abrir.Click += (_, _) => { Close (); ver (); };
    fechar.Click += (_, _) => Close ();
    fundo.Controls.AddRange ([titulo, texto, abrir, fechar]);
    Controls.AddRange ([faixa, fundo]);
  }

  internal static void Tocar (Aviso a, Action ver)
  {
    if (Abertos.Count >= 4) Abertos[0].Close ();
    var f = new Alarme (a, ver);
    Abertos.Add (f);
    f.FormClosed += (_, _) => { Abertos.Remove (f); Arrumar (); };
    Arrumar ();
    f.Show ();
    try { (_som ??= new SoundPlayer (Som ())).Play (); } catch (InvalidOperationException) { /* sem som */ }
  }

  private static void Arrumar ()
  {
    var area = Screen.PrimaryScreen!.WorkingArea;
    var y = area.Bottom - 12;
    foreach (var f in Abertos)
    {
      y -= f.Height + 8;
      f.Location = new Point (area.Right - f.Width - 16, y);
    }
  }

  /// <summary>Três notas curtas, feitas aqui mesmo.</summary>
  private static MemoryStream Som ()
  {
    const int taxa = 22050;
    var am = new List<short> ();
    foreach (var (hz, seg) in new[] { (660.0, .16), (880.0, .16), (1175.0, .4) })
      for (var i = 0; i < taxa * seg; i++)
        am.Add ((short)(Math.Sin (2 * Math.PI * hz * i / taxa) * 9000 * Math.Min (1, i / 200.0) * Math.Exp (-3.0 * i / (taxa * seg))));
    var m = new MemoryStream ();
    using (var w = new BinaryWriter (m, System.Text.Encoding.ASCII, true))
    {
      w.Write ("RIFF"u8); w.Write (36 + am.Count * 2); w.Write ("WAVEfmt "u8); w.Write (16); w.Write ((short)1); w.Write ((short)1);
      w.Write (taxa); w.Write (taxa * 2); w.Write ((short)2); w.Write ((short)16); w.Write ("data"u8); w.Write (am.Count * 2);
      foreach (var x in am) w.Write (x);
    }
    m.Position = 0;
    return m;
  }
}
