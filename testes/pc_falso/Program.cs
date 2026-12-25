// Faz o papel do PC com uma casa inventada, para testar o celular sem a rede de verdade.
// Uso: pc_falso <pasta> [mostrar]. Cria a chave em <pasta>/sync.key e atende na porta 47800.
using System.Security.Cryptography;
using System.Text.Json;
using MinhaRede;

var pasta = Directory.CreateDirectory (args[0]).FullName;
var t = DateTime.Now;
var n = 0;
Ficha F (string nome, string tipo, string sub, string? dono = null, bool on = true, string? deco = null)
{
  n++;
  var ult = on ? t : t.AddHours (-3);
  return new ()
  {
    Id = "ficha" + n, Macs = [$"02-00-00-00-00-{n:X2}"], Nome = nome, Tipo = tipo, Dono = dono, Estado = Estado.Meu, Ip = $"192.168.1.{n}", Presente = on,
    Primeira = t.AddDays (-5), Ultima = ult, Palpite = new (nome, tipo, sub, "um aparelho de exemplo", "é uma casa inventada.", 3),
    Sessoes = [new () { De = t.AddHours (-8), Ate = ult }], UltimaLigacao = deco is null ? null : new (deco, false, "5 GHz", false, ult), Editado = t.AddDays (-1)
  };
}
var d = new Dados
{
  RoteadorMac = "02-00-00-00-00-01", UltimaBoa = t, Vigias = [new () { De = t.AddDays (-1), Ate = t }],
  Fichas = [F ("Roteador", "roteador", ""), F ("Deco Sala", "deco", "TP-Link"), F ("Deco Quarto", "deco", "TP-Link"), F ("Celular da Ana", "celular", "Samsung", "Ana", deco: "Sala"),
    F ("Celular do Beto", "celular", "Apple", "Beto", false, "Quarto"), F ("Notebook", "notebook", "Dell", "Ana", deco: "Sala"), F ("TV da sala", "tv", "TCL", deco: "Sala"), F ("Impressora", "impressora", "Epson")]
};
new Arquivos (pasta).Gravar (d);
File.WriteAllText (Path.Combine (pasta, "sync.key"), Convert.ToBase64String (RandomNumberGenerator.GetBytes (64)));
var v = new Vigilante (new Arquivos (pasta), new Copia (null));
if (args.Contains ("mostrar")) { Console.WriteLine (JsonSerializer.Serialize (v.Retrato (false, false), new JsonSerializerOptions (JsonSerializerDefaults.Web))); return; }
var s = new Sincronia (pasta, v);
s.Escutar ();
Console.WriteLine ("PC de mentira no ar");
for (DateTime? antes = null; ; Thread.Sleep (500))
  if (s.Quando != antes) Console.WriteLine ($"conversou com o celular às {antes = s.Quando:HH:mm:ss}");
