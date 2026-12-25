namespace MinhaRede;

/// <summary>Modo escuro: escolha de cada aparelho (não passa do PC para o celular). O arquivo existe quando está ligado.</summary>
internal static class Tema
{
  private static string Arquivo (string pasta) => Path.Combine (pasta, "modo-escuro.txt");

  internal static bool Escuro (string pasta) => File.Exists (Arquivo (pasta));

  internal static void Gravar (string pasta, bool escuro)
  {
    if (escuro) File.WriteAllText (Arquivo (pasta), "sim");
    else File.Delete (Arquivo (pasta));
  }

  /// <summary>A página já nasce na cor certa, sem piscar em branco.</summary>
  internal static string Vestir (string html, string pasta) => Escuro (pasta) ? html.Replace ("<html lang=\"pt-BR\">", "<html lang=\"pt-BR\" class=\"escuro\">") : html;
}
