using System.Text.Json;
#if !ANDROID && !IOS
using Microsoft.Win32;
#endif

namespace MinhaRede;

/// <summary>
///     Cópia do que você cadastrou (nomes, donos, tipos), no OneDrive pessoal. Não leva horários de ninguém nem a
///     senha do roteador.
/// </summary>
internal sealed class Copia (string? pasta)
{
  private static readonly JsonSerializerOptions Op = new () { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

  internal string? Pasta => pasta;
  internal DateTime? Quando { get; private set; }
  internal int Quantos { get; private set; }
  internal string? Erro { get; private set; }

  /// <summary>Só o OneDrive pessoal. O do trabalho nunca: são dados da família.</summary>
  internal static string? PastaPessoal ()
  {
#if ANDROID || IOS
    return null;
#else
    using var k = Registry.CurrentUser.OpenSubKey (@"Software\Microsoft\OneDrive\Accounts\Personal");
    var p = k?.GetValue ("UserFolder") as string ?? Environment.GetEnvironmentVariable ("OneDriveConsumer");
    return Directory.Exists (p) ? Path.Combine (p, "Aplicativos", "Minha Rede") : null;
#endif
  }

  private static string Arquivo (string roteador) => $"nomes-{roteador.Replace ("-", "")[^6..]}";

  internal static string? Texto (Dados d) => d.RoteadorMac is null ? null : JsonSerializer.Serialize (new Dados
  {
    RoteadorMac = d.RoteadorMac, AlarmeNovo = d.AlarmeNovo, AlarmeInternet = d.AlarmeInternet,
    Saidas = d.Saidas.Where (s => s.Nome is not null).Select (s => new Saida { Ip = s.Ip, Nome = s.Nome, Primeira = s.Primeira.Date, Ultima = s.Ultima.Date }).ToList (),
    Fichas = d.Fichas.Where (f => f.Estado != Estado.Novo).Select (f => new Ficha
    {
      Id = f.Id, Macs = f.Macs, Nome = f.Nome, Tipo = f.Tipo, Dono = f.Dono, Comodo = f.Comodo, Estado = f.Estado, Palpite = f.Palpite,
      Primeira = f.Primeira.Date, Ultima = f.Ultima.Date, AlarmeEntrar = f.AlarmeEntrar, AlarmeSair = f.AlarmeSair, ContaPessoa = f.ContaPessoa
    }).ToList ()
  }, Op);

  internal void Guardar (string roteador, string texto, int quantos, DateTime agora)
  {
    if (pasta is null) { Erro = "Não achei o OneDrive pessoal neste PC. Os nomes estão guardados só aqui."; return; }
    try
    {
      Directory.CreateDirectory (pasta);
      var nome = Arquivo (roteador);
      var a = Path.Combine (pasta, nome + ".json");
      if (!File.Exists (a) || File.ReadAllText (a) != texto)
      {
        // Uma versão antiga por dia, as 10 últimas: se algo for apagado por engano, dá para voltar.
        if (File.Exists (a))
        {
          var velha = Path.Combine (pasta, $"{nome} {File.GetLastWriteTime (a):yyyy-MM-dd}.json");
          if (!File.Exists (velha)) File.Copy (a, velha);
          foreach (var x in Directory.GetFiles (pasta, nome + " ????-??-??.json").OrderDescending ().Skip (10)) File.Delete (x);
        }
        File.WriteAllText (a + ".novo", texto);
        File.Move (a + ".novo", a, true);
      }
      (Quando, Quantos, Erro) = (agora, quantos, null);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Erro = "Não consegui gravar a cópia dos nomes no OneDrive. Tento de novo em um minuto."; }
  }

  /// <summary>Usado só quando não há nenhum aparelho cadastrado e o roteador é o mesmo da cópia.</summary>
  internal Dados? Ler (string roteador)
  {
    if (pasta is null) return null;
    try
    {
      var a = Path.Combine (pasta, Arquivo (roteador) + ".json");
      return File.Exists (a) && JsonSerializer.Deserialize<Dados> (File.ReadAllText (a)) is { } d && d.RoteadorMac == roteador ? d : null;
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
  }
}
