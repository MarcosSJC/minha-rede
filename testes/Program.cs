using System.Security.Cryptography;
using System.Diagnostics;
using MinhaRede;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args is ["roteador", var url]) return Roteador1 (url);
if (args.Contains ("rede")) { Rede1 (); return 0; }

var falhas = 0;
void Ok (string n, bool c) { Console.WriteLine ((c ? "ok     " : "FALHOU ") + n); if (!c) falhas++; }
var t0 = new DateTime (2026, 12, 21, 10, 0, 0);
const string R = "EC-75-0C-00-00-01", TV = "00-7C-2D-00-00-02", CEL = "3A-4A-85-00-00-03", NOVO = "02-00-00-00-00-04", PC = "E8-80-88-00-00-05", PC2 = "C4-D0-E3-00-00-06";
HashSet<string> eu = [PC, PC2];
Dictionary<string, string> M (params string[] m) => m.Select ((x, i) => (x, i)).ToDictionary (x => x.x, x => "192.168.1." + (x.i + 1));
Palpite Tipo (string t, string? un = null, string? an = null) => new ("X", t, "", "", "", 3, un, an);
Vigia Pronto ()
{
  var v = new Vigia (new Dados { Fichas = [new Ficha { Macs = [R], Estado = Estado.Meu, Presente = true, Primeira = t0, Ultima = t0, Palpite = Tipo ("roteador") }] });
  foreach (var m in new[] { TV, CEL }) v.Dados.Fichas.Add (new Ficha { Macs = [m], Estado = Estado.Meu, Presente = true, Primeira = t0, Ultima = t0, Palpite = Tipo (m == TV ? "tv" : "celular") });
  v.Presenca (M (R, TV, CEL, PC), eu, R, t0);
  return v;
}

{
  var u = Pronto ();
  u.Achar (TV)!.UltimaLigacao = new ("Deco - Sala", false, "5 GHz", false, t0);
  for (var i = 1; i < 9; i++) u.Presenca (M (R, PC), eu, R, t0.AddMinutes (i));
  Ok ("ao sair, registra em qual Deco estava", u.Eventos.Any (e => e.Texto.Contains ("saiu (última resposta às 10h00, no Deco Sala)")) && u.Achar (TV)!.UltimaLigacao is not null);
  var w = Pronto ();
  w.Achar (TV)!.UltimaLigacao = new ("Deco - Sala", false, null, false, t0.AddDays (-1));
  for (var i = 1; i < 9; i++) w.Presenca (M (R, PC), eu, R, t0.AddMinutes (i));
  Ok ("Deco de outra vez não entra no registro", w.Eventos.Any (e => e.Texto.EndsWith ("saiu (última resposta às 10h00)")));
}
var c = new Vigia (new Dados ());
Ok ("censo: todos novos, nenhum aviso", c.Presenca (M (R, TV, CEL, PC), eu, R, t0).Count == 4 && c.Avisos (t0).Count == 0);
Ok ("roteador e este PC já confirmados; os outros não", c.Dados.Fichas.Count (f => f.Estado == Estado.Meu) == 2);
c.Presenca (M (R, TV, CEL, PC, PC2), eu, R, t0.AddMinutes (1));
Ok ("Wi-Fi e cabo deste PC são uma ficha só", c.Dados.Fichas.Count == 4);
Ok ("fim do censo não aprova ninguém", c.Avisos (t0).Count == 0 && c.Dados.Fichas.Count (f => f.Estado == Estado.Novo) == 2);

var v = Pronto ();
v.Presenca (M (R, TV, CEL, PC, NOVO), eu, R, t0.AddMinutes (1));
var av = v.Avisos (t0.AddMinutes (1));
Ok ("novo após o censo: um aviso de endereço privado", av.Count == 1 && av[0].Texto.Contains ("endereço privado às 10h01"));
v.Presenca (M (R, TV, CEL, PC), eu, R, t0.AddMinutes (40));
v.Presenca (M (R, TV, CEL, PC), eu, R, t0.AddMinutes (41));
Ok ("celular some só depois de 30 min", !v.Achar (NOVO)!.Presente);
v.Presenca (M (R, TV, CEL, PC, NOVO), eu, R, t0.AddMinutes (50));
Ok ("sair e voltar não repete aviso", v.Avisos (t0.AddMinutes (50)).Count == 0 && v.Achar (NOVO)!.Presente);

v = Pronto ();
v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (40)); v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (41));
Ok ("celular calado mais de meia hora: saiu, com a hora da última resposta", !v.Achar (CEL)!.Presente && v.Eventos.Any (e => e.Texto.Contains ("saiu (última resposta às 10h00)")));
v = Pronto ();
foreach (var min in new[] { 20, 40, 41, 150 })
{
  var soma = M (R, TV, PC); v.SomarDecos (soma, [CEL, TV]);
  v.Presenca (soma, eu, R, t0.AddMinutes (min));
}
Ok ("celular dormindo que o Deco ainda vê: continua conectado", v.Achar (CEL)!.Presente && !v.Eventos.Any (e => e.Texto.Contains ("saiu")));
v = Pronto ();
v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (2)); v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (3));
Ok ("tela: calado 3 min ainda aparece conectado", v.Dados.Online (v.Achar (CEL)!));
v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (6));
Ok ("tela: calado 6 min já aparece cinza, sem registrar saída ainda", !v.Dados.Online (v.Achar (CEL)!) && v.Dados.Online (v.Achar (TV)!) && !v.Eventos.Any (e => e.Texto.Contains ("saiu")));
v.Presenca (M (R, TV, PC, CEL), eu, R, t0.AddMinutes (8));
Ok ("tela: voltou a responder, volta a conectado", v.Dados.Online (v.Achar (CEL)!));
v = Pronto (); v.LeituraDosDecos ([TV]);
v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (6)); v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (7));
Ok ("uma leitura dos Decos sem ele: ainda espera", v.Achar (CEL)!.Presente);
v.LeituraDosDecos ([]); v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (8));
Ok ("leitura vazia dos Decos não conta", v.Achar (CEL)!.Presente);
v.LeituraDosDecos ([TV, CEL]); v.LeituraDosDecos ([TV]); v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (9));
Ok ("reapareceu no Deco: a contagem recomeça", v.Achar (CEL)!.Presente);
v.LeituraDosDecos ([TV]); v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (10));
Ok ("duas leituras seguidas sem ele e calado 5 min: saiu, com a hora da última resposta", !v.Achar (CEL)!.Presente && v.Eventos.Any (e => e.Texto.Contains ("saiu (última resposta às 10h00)")));
v = Pronto (); v.LeituraDosDecos ([TV]); v.LeituraDosDecos ([TV]);
v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (2)); v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (3));
Ok ("sem os Decos, mas calado há só 3 min: espera", v.Achar (CEL)!.Presente);
var soTv = M (R, PC); v.SomarDecos (soTv, [TV, "AA-AA-AA-AA-AA-01"]);
Ok ("o Deco só vale para celular e relógio já conhecidos", soTv.Count == 2);
var vr = new Vigia (Pronto ().Dados); vr.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (25));
Ok ("ao abrir o app, celular calado há menos de meia hora continua em casa", vr.Achar (CEL)!.Presente);

v = Pronto ();
for (var i = 1; i <= 4; i++) v.Presenca (M (R, PC), eu, R, t0.AddMinutes (i));
Ok ("TV: 4 faltas ainda conectada", v.Achar (TV)!.Presente);
v.Presenca (M (R, PC), eu, R, t0.AddMinutes (5));
Ok ("TV: 5 faltas apaga; celular segue", !v.Achar (TV)!.Presente && v.Achar (CEL)!.Presente);
v.Presenca (M (R, PC, TV), eu, R, t0.AddMinutes (6));
Ok ("confirmado que volta não avisa", v.Avisos (t0.AddMinutes (6)).Count == 0);

v = Pronto ();
v.Presenca (M (R, TV, CEL, PC, NOVO, "DA-C5-EF-00-00-07", "DA-C5-EF-00-00-08"), eu, R, t0.AddMinutes (1));
av = v.Avisos (t0.AddMinutes (1));
Ok ("3 novos: um resumo", av.Count == 1 && av[0].Titulo.StartsWith ("3 aparelhos"));

v = Pronto ();
v.Presenca (M (R, NOVO, PC), eu, R, t0.AddMinutes (1)); v.Avisos (t0.AddMinutes (1));
var x = v.Achar (NOVO)!; x.Estado = Estado.NaoConheco; x.AvisadoEm = null;
v.Presenca (M (R, PC), eu, R, t0.AddMinutes (32)); v.Presenca (M (R, PC), eu, R, t0.AddMinutes (33));
v.Presenca (M (R, PC, NOVO), eu, R, t0.AddMinutes (90));
Ok ("não reconhecido volta após 1 h: avisa", v.Avisos (t0.AddMinutes (90)).Count == 1);
v.Presenca (M (R, PC), eu, R, t0.AddMinutes (130)); v.Presenca (M (R, PC), eu, R, t0.AddMinutes (131)); v.Presenca (M (R, PC, NOVO), eu, R, t0.AddMinutes (200));
Ok ("e no máximo uma vez por dia", v.Avisos (t0.AddMinutes (200)).Count == 0);

v = Pronto ();
v.Presenca (M (R, NOVO, PC), eu, R, t0.AddMinutes (1)); v.Avisos (t0.AddMinutes (1)); v.Achar (NOVO)!.Estado = Estado.Visita;
v.Presenca (M (R, PC), eu, R, t0.AddMinutes (40)); v.Presenca (M (R, PC), eu, R, t0.AddMinutes (41)); v.Presenca (M (R, PC, NOVO), eu, R, t0.AddDays (8));
Ok ("visita após 7 dias pergunta de novo", v.Achar (NOVO)!.Estado == Estado.Novo && v.Avisos (t0.AddDays (8)).Count == 1);

v = Pronto ();
v.Identificar (CEL, Tipo ("celular", "serie1", "S26 de Ana"));
v.Presenca (M (R, TV, CEL, PC, NOVO), eu, R, t0.AddMinutes (1)); v.Identificar (NOVO, Tipo ("celular", "serie1"));
Ok ("antigo presente: não sugere o mesmo", v.Achar (NOVO)!.MesmoQue is null);
v = Pronto ();
v.Identificar (CEL, Tipo ("celular", "serie1"));
v.Presenca (M (R, TV, PC, NOVO), eu, R, t0.AddMinutes (1)); v.Identificar (NOVO, Tipo ("celular", "serie1"));
Ok ("celular trocou de endereço: sugere o mesmo", v.Achar (NOVO)!.MesmoQue == v.Achar (CEL)!.Id);
v.Juntar (v.Achar (NOVO)!.Id, v.Achar (CEL)!.Id);
Ok ("juntar mantém uma ficha confirmada", v.Achar (NOVO) == v.Achar (CEL) && v.Achar (CEL)!.Estado == Estado.Meu);

v = Pronto ();
v.Achar (CEL)!.AlarmeSair = v.Achar (CEL)!.AlarmeEntrar = true;
for (var i = 1; i <= 2; i++) v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (i));
Ok ("alarme: 2 min sem resposta ainda não toca", v.Avisos (t0.AddMinutes (2)).Count == 0);
v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (3)); av = v.Avisos (t0.AddMinutes (3));
Ok ("alarme de saída com a hora da última resposta", av.Count == 1 && av[0].Titulo.EndsWith ("desconectou") && av[0].Texto.Contains ("às 10h00"));
v.Presenca (M (R, TV, PC), eu, R, t0.AddMinutes (4));
Ok ("não repete", v.Avisos (t0.AddMinutes (4)).Count == 0);
v.Presenca (M (R, TV, PC, CEL), eu, R, t0.AddMinutes (60)); av = v.Avisos (t0.AddMinutes (60));
Ok ("alarme de entrada", av.Count == 1 && av[0].Titulo.EndsWith (" conectou") && av[0].Texto.Contains ("às 11h00"));
Ok ("horários: dois períodos", v.Achar (CEL)!.Sessoes.Count == 2);
v = Pronto (); v.Dados.AlarmeNovo = false;
v.Presenca (M (R, TV, CEL, PC, NOVO), eu, R, t0.AddMinutes (1));
Ok ("alarme de novo desligado: silêncio", v.Avisos (t0.AddMinutes (1)).Count == 0);

byte[] Dhcp (params (byte Op, byte[] V)[] ops)
{
  var b = new byte[240]; b[0] = 1; b[1] = 1; b[2] = 6;
  new byte[] { 0xDA, 0xC5, 0xEF, 0, 0, 4 }.CopyTo (b, 28); new byte[] { 0x63, 0x82, 0x53, 0x63 }.CopyTo (b, 236);
  return [.. b, .. ops.SelectMany (o => new[] { o.Op, (byte)o.V.Length }.Concat (o.V)), 255];
}
byte[] T (string s) => System.Text.Encoding.UTF8.GetBytes (s);
Palpite Pal (byte[] b) { var r = Escuta.LerDhcp (b)!.Value; return Identificacao.Adivinhar (r.Mac, r.Pistas, false, false); }
var g = Pal (Dhcp ((53, [1]), (12, T ("Galaxy-de-Ana")), (60, T ("android-dhcp-15"))));
Ok ("DHCP: Android com nome", g is { Nome: "Galaxy de Ana", Sub: "Android 15", Certeza: 3 });
g = Pal (Dhcp ((12, T ("Redmi-Note-11"))));
Ok ("DHCP: celular só com o nome", g is { Nome: "Redmi Note 11", Tipo: "celular", Certeza: 3 });
g = Pal (Dhcp ((12, T ("Galaxy-Watch6-DAC5")), (60, T ("android-dhcp-14"))));
Ok ("DHCP: smartwatch pelo nome", g is { Nome: "Galaxy Watch6 DAC5", Tipo: "relogio" });
g = Pal (Dhcp ((12, T ("iPhone")), (55, [1, 121, 3, 6, 15, 108, 114, 119, 162, 252])));
Ok ("DHCP: iPhone", g is { Nome: "iPhone", Sub: "Apple", Tipo: "celular" });
Ok ("DHCP cortado ou de outro tipo: ignora", Escuta.LerDhcp (new byte[100]) is null && Escuta.LerDhcp (new byte[300]) is null
    && Escuta.LerDhcp ([.. Dhcp ((12, T ("abcdef"))).Take (245)]) is { Pistas.DhcpNome: null });

var gp = new Pistas { DhcpNome = "Galaxy", Deco = true }; gp.Servicos.Add ("_x._tcp"); gp.Dados["Model"] = "A";
var vp = System.Text.Json.JsonSerializer.Deserialize<Pistas> (System.Text.Json.JsonSerializer.Serialize (gp))!;
Ok ("pistas sobrevivem ao reinício", vp.DhcpNome == "Galaxy" && vp.Deco && vp.Servicos.Contains ("_x._tcp") && vp.Dados["model"] == "A");

// Internet
var dn = new Dados (); var evn = new List<string> ();
var ni = new RegrasInternet (dn, (_, x) => evn.Add (x));
DateTime S (int s) => t0.AddSeconds (s);
ni.Amostra ("ok", S (0)); ni.Amostra ("internet", S (15)); ni.Amostra ("ok", S (20));
Ok ("internet: uma falha só não é queda", dn.Quedas.Count == 0 && ni.Estado == "ok" && !ni.Atento);
ni.Amostra ("internet", S (30)); ni.Amostra ("internet", S (35));
Ok ("internet: duas falhas abrem a queda na hora da primeira", ni.Estado == "internet" && ni.Atual!.De == S (30) && ni.Avisos.Count == 0);
for (var i = 40; i <= 300; i += 5) ni.Amostra ("internet", S (i));
ni.Amostra ("ok", S (305)); ni.Amostra ("internet", S (310)); ni.Amostra ("ok", S (330));
Ok ("internet: um acerto isolado não encerra", ni.Atual is not null);
ni.Amostra ("ok", S (335));
Ok ("internet: volta com a hora certa", ni.Estado == "ok" && dn.Quedas is [{ Aberta: false, FimIncerto: false } q1] && q1.Ate == S (330) && evn[^1].Contains ("5 minutos"));
dn.AlarmeInternet = true;
ni.Amostra ("internet", S (350)); ni.Amostra ("internet", S (355)); ni.Amostra ("casa", S (360)); ni.Amostra ("casa", S (365)); ni.Amostra ("internet", S (400));
Ok ("roteador reiniciando: causa vira casa e fica", dn.Quedas[^1].Causa == "casa" && ni.Avisos.Count == 1);
ni.Amostra ("ok", S (3000));
Ok ("PC dormiu na queda: fim incerto, sem inventar duração", dn.Quedas[^1] is { Aberta: false, FimIncerto: true } q2 && q2.Ate == S (400) && ni.Estado == "ok");
ni.Amostra ("internet", S (3015)); ni.Amostra ("pausa", S (3020)); ni.Amostra ("internet", S (3025));
Ok ("fora de casa: pausa e não conta", dn.Quedas.Count == 2 && ni.Estado == "pausa");
ni.Amostra ("internet", S (3030));
Ok ("reabrir o app com queda aberta: fecha como incerta", new RegrasInternet (dn, (_, _) => { }).Atual is null && dn.Quedas[^1].FimIncerto);
ni.Amostra ("ok", t0.AddDays (100));
Ok ("quedas com mais de 90 dias somem", dn.Quedas.Count == 0);

// Duas internets
var ds = new Dados (); var evs = new List<string> ();
var ns = new RegrasInternet (ds, (_, x) => evs.Add (x));
List<Sonda> Son (int vivo, int claro, bool claroOk = true) => [.. Enumerable.Range (0, vivo).Select (i => new Sonda ("v" + i, "192.168.15.1", true, 6)), .. Enumerable.Range (0, claro).Select (i => new Sonda ("c" + i, "10.59.64.1", claroOk, claroOk ? 16 : null)), new Sonda ("x", null, true, 7)];
for (var i = 0; i < 5; i++) ns.Amostra ("ok", S (i * 15), Son (9, 2));
Ok ("duas internets: acha e dá palpite de nome", ds.Saidas.Count == 2 && ds.Saidas.All (s => s.Estado == "funcionando") && RegrasInternet.NomeDe (ds.Saidas[1], ds.Saidas) == "Claro" && evs.Count == 1);
var (parte, msv) = ns.Uso (ds.Saidas[0]);
Ok ("duas internets: parte e tempo de resposta", Math.Abs (parte - 9 / 11.0) < 0.01 && msv == 6);
for (var i = 5; i < 8; i++) ns.Amostra ("ok", S (i * 15), Son (11, 0));
Ok ("roteador para de usar uma: espera 1 minuto", ds.Saidas[1].Estado == "funcionando");
ds.AlarmeInternet = true;
ns.Amostra ("ok", S (120), Son (11, 0));
Ok ("roteador para de usar uma: avisa e diz por onde vai", ds.Saidas[1] is { Estado: "semUso", Quedas: [{ Aberta: true }] } && ns.Avisos is [{ Texto: var tv }] && tv.Contains ("Vivo") && ns.Estado == "ok");
for (var i = 9; i < 12; i++) ns.Amostra ("ok", S (i * 15), Son (9, 2, false));
Ok ("mandando por ela e nada volta: falhando", ds.Saidas[1] is { Estado: "falhando", Quedas: [{ Aberta: true, Causa: "falhando" }] });
ns.Amostra ("ok", S (200), Son (9, 2));
Ok ("volta: fecha a queda dela", ds.Saidas[1] is { Estado: "funcionando", Quedas: [{ Aberta: false }] } && evs[^1].StartsWith ("Claro voltou"));
ns.Amostra ("ok", S (215), [new Sonda ("x", null, true, 5)]);
Ok ("rodada sem saída conhecida não conta como ausência", ds.Saidas.All (s => s.Estado == "funcionando"));
ds.Saidas[0].Nome = "Vivo Fibra"; ds.RoteadorMac = R;
Ok ("nome dado vai para a cópia", Copia.Texto (ds)!.Contains ("Vivo Fibra") && !Copia.Texto (ds)!.Contains ("10.59.64.1"));

// Estado das internets lido do roteador
using (var on = System.Text.Json.JsonDocument.Parse ("""{ "id":1, "result":[ { "state":"up", "t_label":"WAN1", "index":1, "interface":"WAN1" }, { "state":"down", "t_label":"WAN/LAN2", "index":2, "interface":"WAN2" } ], "error_code":"0" }"""))
using (var bal = System.Text.Json.JsonDocument.Parse ("""{ "id":1, "result":{ "use_iface":[ "WAN1", "WAN2" ], "balance_state":"on", "special_state":"off" }, "error_code":"0" }"""))
{
  var w = Roteador.Wans (on.RootElement, bal.RootElement);
  Ok ("roteador: lê cada entrada e a divisão", w.Links.Count == 2 && w.Links[0].Ligada && !w.Links[1].Ligada && w.Links[1].Rotulo == "WAN/LAN2" && w.Divide && w.Usa.Count == 2);
  var nomesW = new Dictionary<string, string> { ["WAN2"] = "Claro" };
  var antes = w with { Links = [w.Links[0], w.Links[1] with { Ligada = true }] };
  Ok ("roteador: avisa a queda com o nome dado", RegrasWan.Mudancas (antes, w, nomesW).SequenceEqual (["O roteador diz que a Claro caiu"]));
  Ok ("roteador: primeira leitura não gera aviso", RegrasWan.Mudancas (null, w, nomesW).Count == 0);
  Ok ("roteador: sem nome usa o da porta", RegrasWan.Nome (w.Links[1], []) == "WAN/LAN2");
  using var st = System.Text.Json.JsonDocument.Parse ("""{ "id":1, "result":{ "normal":[ { "ipaddr":"192.168.15.2", "gateway":"192.168.15.1", "t_name":"WAN1", "t_label":"WAN1" }, { "ipaddr":"100.65.162.123", "gateway":"100.65.160.1", "t_name":"WAN2", "t_label":"WAN/LAN2" }, { "ipaddr":"192.168.1.1", "t_name":"LAN1" } ] }, "error_code":"0" }""");
  var w2 = Roteador.Wans (on.RootElement, bal.RootElement, st.RootElement);
  var sv = new List<Saida> { new () { Ip = "192.168.15.1" }, new () { Ip = "10.59.64.1" } };
  Ok ("roteador: lê o gateway de cada porta", w2.Links[0].Gateway == "192.168.15.1" && w2.Links[1].Ip == "100.65.162.123");
  Ok ("roteador: porta do modem 15.1 é a Vivo; a outra, Claro", RegrasWan.Nome (w2.Links[0], [], sv, w2.Links) == "Vivo" && RegrasWan.Nome (w2.Links[1], [], sv, w2.Links) == "Claro");
  Ok ("roteador: nome dado por você vence", RegrasWan.Nome (w2.Links[1], nomesW, sv, w2.Links) == "Claro" && RegrasWan.Nome (w2.Links[0], new () { ["WAN1"] = "Fibra" }, sv, w2.Links) == "Fibra");
}

// Pessoas
Ficha F (string dono, string tipo, string nome, bool on, Estado e = Estado.Meu, int min = 0) => new () { Macs = [Guid.NewGuid ().ToString ()], Dono = dono, Tipo = tipo, Nome = nome, Presente = on, Estado = e, Ultima = t0.AddMinutes (min) };
var dp = new Dados { Fichas = [F ("Ana", "celular", "S22", false, min: 5), F ("ana ", "tv", "TV", true), F ("Ana", "celular", "iPad", true), F ("Bia", "celular", "M54", true), F ("Zé", "celular", "iPhone", false, Estado.Visita), F ("Léo", "celular", "S23", true, Estado.Visita), F ("Rui", "celular", "X", true, Estado.NaoConheco)] };
var vq = new Vigia (dp); var pe = vq.Pessoas ();
Ok ("pessoas: TV e iPad não contam; visita só presente", pe.Select (p => (p.Nome, p.EmCasa, p.Visita)).SequenceEqual ([("Ana", false, false), ("Bia", true, false), ("Léo", true, true)]) && pe[0].Visto == t0.AddMinutes (5));
dp.Fichas[2].ContaPessoa = true; dp.Fichas[3].ContaPessoa = false; pe = vq.Pessoas ();
Ok ("pessoas: respeita o que você marcou", pe[0].EmCasa && pe.All (p => p.Nome != "Bia"));

// Cópia
var pc = Path.Combine (Path.GetTempPath (), "minharede-copia-" + Guid.NewGuid ().ToString ("N"));
var dc = Pronto ().Dados;
dc.RoteadorMac = R; var ftv = dc.Fichas.Find (f => f.Macs.Contains (TV))!; (ftv.Nome, ftv.Dono, ftv.Pistas) = ("TV da sala", "Ana", new Pistas { DhcpNome = "segredo" });
var cp = new Copia (pc); var tx = Copia.Texto (dc)!;
cp.Guardar (R, tx, 1, t0); cp.Guardar (R, tx, 1, t0);
Ok ("cópia: grava, sem repetir versão igual", Directory.GetFiles (pc).Length == 1 && cp.Erro is null);
cp.Guardar (R, tx + " ", 1, t0); cp.Guardar (R, tx, 1, t0);
Ok ("cópia: guarda uma versão antiga por dia", Directory.GetFiles (pc).Length == 2);
Ok ("cópia: não leva horários nem pistas", !tx.Contains ("\"De\"") && !tx.Contains ("segredo"));
var vz = new Vigia (new Dados ()); vz.Recuperar (new Copia (pc).Ler (R)!, t0); vz.Presenca (M (R, TV, PC), eu, R, t0);
Ok ("cópia: recupera nomes em silêncio", vz.Achar (TV) is { Nome: "TV da sala", Dono: "Ana", Presente: true } && vz.Avisos (t0).Count == 0);
Ok ("cópia: de outro roteador não serve", new Copia (pc).Ler (NOVO) is null);
var cn = new Copia (null); cn.Guardar (R, tx, 1, t0);
Ok ("sem OneDrive: avisa e segue", cn.Ler (R) is null && cn.Erro is not null);
Directory.Delete (pc, true);

var pasta = Path.Combine (Path.GetTempPath (), "minharede-teste-" + Guid.NewGuid ().ToString ("N"));
var a = new Arquivos (pasta);
a.Gravar (v.Dados); a.Gravar (v.Dados);
Ok ("grava e lê", a.Ler ().Fichas.Count == v.Dados.Fichas.Count);
File.WriteAllText (Path.Combine (pasta, "aparelhos.json"), "{\"Fich");
Ok ("arquivo cortado: usa o anterior", a.Ler ().Fichas.Count == v.Dados.Fichas.Count);
a.Anotar ([new (t0, "oi")]);
Ok ("eventos", a.LerEventos (t0.AddDays (1)).Count == 1 && a.LerEventos (t0.AddDays (100)).Count == 0);
Directory.Delete (pasta, true);

// Decos: a cifra precisa bater com a da página deles.
using (var rsa = System.Security.Cryptography.RSA.Create (512))
{
  var pr = rsa.ExportParameters (false);
  var (dmod, dexp) = (Convert.ToHexString (pr.Modulus!), Convert.ToHexString (pr.Exponent!).TrimStart ('0'));
  var c1 = Decos.Rsa ("Senha-çá&1%", dmod, dexp);
  Ok ("deco: RSA PKCS#1 que o Windows abre", c1.Length == 128 && System.Text.Encoding.UTF8.GetString (rsa.Decrypt (Convert.FromHexString (c1), System.Security.Cryptography.RSAEncryptionPadding.Pkcs1)) == "Senha-çá&1%");
  Ok ("deco: cada vez sai diferente", Decos.Rsa ("x", dmod, dexp) != Decos.Rsa ("x", dmod, dexp));
  var cf = new CifraDeco (dmod, dexp, 1000, Decos.Md5 ("admin" + "abc"), "1234567890123456", "6543210987654321");
  var ass = cf.Assinatura (1044, true);
  var t = string.Concat (Enumerable.Range (0, ass.Length / 128).Select (i => System.Text.Encoding.ASCII.GetString (rsa.Decrypt (Convert.FromHexString (ass.Substring (i * 128, 128)), System.Security.Cryptography.RSAEncryptionPadding.Pkcs1))));
  Ok ("deco: assinatura em pedaços de 53", t == "k=1234567890123456&i=6543210987654321&h=" + Decos.Md5 ("adminabc") + "&s=1044" && ass.Length == 256);
  Ok ("deco: md5", Decos.Md5 ("admin") == "21232f297a57a5a743894a0e4a801fc3");
  var fe = cf.Fechar ("{\"operation\":\"read\"}");
  using var aes = System.Security.Cryptography.Aes.Create ();
  aes.Key = System.Text.Encoding.UTF8.GetBytes ("1234567890123456");
  Ok ("deco: AES-CBC com chave de 16 dígitos", System.Text.Encoding.UTF8.GetString (aes.DecryptCbc (Convert.FromBase64String (fe), System.Text.Encoding.UTF8.GetBytes ("6543210987654321"))) == "{\"operation\":\"read\"}" && cf.Abrir (fe) == "{\"operation\":\"read\"}");
  var corpo = cf.Corpo ("{}", false);
  Ok ("deco: corpo sign + data", corpo.StartsWith ("sign=") && corpo.Contains ("&data=") && !corpo[(corpo.IndexOf ("&data=") + 6)..].Contains ('+'));
}
var dl = System.Text.Json.JsonDocument.Parse ("""{"error_code":0,"result":{"device_list":[{"mac":"AA:BB:CC:00:00:10","nickname":"U2FsYQ==","role":"master"}]}}""").RootElement;
var cl = System.Text.Json.JsonDocument.Parse ("""{"error_code":0,"result":{"client_list":[{"mac":"aa:bb:cc:00:00:01","wire_type":"wireless","connection_type":"band5","online":true,"interface":"main","access_host":"AA:BB:CC:00:00:10"},{"mac":"AA-BB-CC-00-00-02","wire_type":"wired","online":true},{"mac":"AA-BB-CC-00-00-03","connection_type":"band2_4","wire_type":"wireless","interface":"guest"},{"mac":"AA-BB-CC-00-00-04","online":false}]}}""").RootElement;
var ld = Decos.Ler (dl, cl);
Ok ("deco: lê wi-fi 5 GHz e o Deco", ld.Clientes["AA-BB-CC-00-00-01"] == new Ligacao (false, "5 GHz", "AA-BB-CC-00-00-10", false));
Ok ("deco: cabo, 2,4 GHz de visitas, ignora desligado", ld.Clientes["AA-BB-CC-00-00-02"].Cabo && ld.Clientes["AA-BB-CC-00-00-03"] is { Banda: "2,4 GHz", Visitas: true } && !ld.Clientes.ContainsKey ("AA-BB-CC-00-00-04"));
Ok ("deco: nome do Deco em base64", ld.Nomes["AA-BB-CC-00-00-10"] == "Sala");
// ---------- Sincronia PC <-> celular ----------
{
  var k = RandomNumberGenerator.GetBytes (64);
  var cf = Sincronia.Fechar (k, "olá"u8.ToArray ());
  Ok ("sincronia: abre com a chave certa", Sincronia.Abrir (k, cf) is { } aberto && System.Text.Encoding.UTF8.GetString (aberto) == "olá");
  Ok ("sincronia: chave errada não abre", Sincronia.Abrir (RandomNumberGenerator.GetBytes (64), cf) is null);
  cf[^1] ^= 1;
  Ok ("sincronia: mexido no caminho não abre", Sincronia.Abrir (k, cf) is null);
  string Pasta (Dados d) { var p = Path.Combine (Path.GetTempPath (), "mr-sinc-" + Guid.NewGuid ().ToString ("N")); new Arquivos (p).Gravar (d); return p; }
  Dados Um () => new () { Fichas = [new Ficha { Id = "a1", Macs = ["AA-BB-CC-00-00-01"], Nome = "Celular", Estado = Estado.Meu }] };
  var sPc = new Vigilante (new Arquivos (Pasta (Um ())), new Copia (null));
  var sCel = new Vigilante (new Arquivos (Pasta (Um ())), new Copia (null));
  sCel.Mexer ("a1", f => (f.Nome, f.Dono) = ("Celular da Ana", "Ana"));
  Ok ("sincronia: nome mudado no celular chega ao PC", sPc.Aplicar (sCel.Cadastros ()) == 1 && sPc.Cadastros ()[0] is { Nome: "Celular da Ana", Dono: "Ana" });
  Ok ("sincronia: o mais velho não sobrescreve o novo", sCel.Aplicar (new Vigilante (new Arquivos (Pasta (Um ())), new Copia (null)).Cadastros ()) == 0 && sCel.Cadastros ()[0].Nome == "Celular da Ana");
  Thread.Sleep (20);
  sPc.Mexer ("a1", f => f.Comodo = "Sala");
  Ok ("sincronia: e volta para o celular", sCel.Aplicar (sPc.Cadastros ()) == 1 && sCel.Cadastros ()[0].Comodo == "Sala");
  var telaPc = System.Text.Json.JsonDocument.Parse ("{\"fichas\":[{\"macs\":[\"" + sCel.Cadastros ()[0].Macs[0] + "\"],\"ligou\":{\"cabo\":false,\"banda\":\"5 GHz\",\"deco\":\"Deco - Sala\",\"visitas\":false,\"quando\":\"2026-12-22T17:00:05-03:00\"}},{\"macs\":[\"XX\"],\"ligou\":null}]}").RootElement;
  sCel.AprenderLigacoes (telaPc);
  Ok ("sincronia: o celular guarda o último Deco que o PC viu", System.Text.Json.JsonSerializer.Serialize (sCel.Retrato (false, false)).Contains ("Deco - Sala"));
}
Console.WriteLine (falhas == 0 ? "TUDO CERTO" : $"{falhas} FALHAS");
return falhas;

static void Rede1 ()
{
  var p = Rede.AcharPlaca ();
  Console.WriteLine (p);
  if (p is null) return;
  var s = Stopwatch.StartNew ();
  for (var i = 0; i < 3; i++) { s.Restart (); var m = Rede.Mac (p, p.Roteador); Console.WriteLine ($"roteador {m} {s.Elapsed.TotalMilliseconds:0.0} ms"); }
  var macs = new Dictionary<string, string> ();
  for (var i = 0; i < 1; i++)
  {
    s.Restart ();
    var (m, sem) = Rede.Varrer (p);
    Console.WriteLine ($"varredura {m.Count} aparelhos, sem MAC: {string.Join (",", sem)}, {s.Elapsed.TotalSeconds:0.0} s");
    foreach (var (k, ip) in m) macs[k] = ip;
  }
  s.Restart ();
  var ips = macs.Values.ToList ();
  var d = Descoberta.Ouvir (p, ips, ips);
  Console.WriteLine ($"descoberta {s.Elapsed.TotalSeconds:0.0} s");
  foreach (var (k, ip) in macs.OrderBy (x => Rede.Num (System.Net.IPAddress.Parse (x.Value))))
  {
    var g = Identificacao.Adivinhar (k, d[ip], ip == p.Roteador.ToString (), Rede.MacsDestePc ().Contains (k));
    Console.WriteLine ($"{ip,-14} {g.Certeza} {g.Tipo,-10} {g.Nome} | {g.Sub} | {g.Anunciado} | {Identificacao.Fabricante (k)}");
  }
}

// Conversa com testes/roteador_falso.py. Nunca com o de verdade.
int Roteador1 (string url)
{
  var ruim = 0;
  void V (string n, bool c) { Console.WriteLine ((c ? "ok     " : "FALHOU ") + n); if (!c) ruim++; }
  var pasta = Path.Combine (Path.GetTempPath (), "mr-" + Guid.NewGuid ().ToString ("N"));
  var r = new Roteador (pasta);
  string Falha (Action a) { try { a (); return ""; } catch (ErroRoteador e) { return e.Message; } }
  V ("sem senha guardada: não tenta", r.LerNomes (url) is null && r.Erro is null);
  V ("senha errada: avisa e não guarda", Falha (() => r.Conectar (url, "admin", "errada1")).Contains ("Restam 9") && !r.Configurado);
  var l = r.Conectar (url, "admin", "Senha-certa&1%");
  V ("lê os nomes", l.Count == 2 && l.Contains (("02-00-00-00-00-04", "A23-de-Ana")) && l.Contains (("02-00-00-00-00-07", "Redmi-Note-11")));
  V ("guarda e lê sozinho", r.Configurado && new Roteador (pasta).LerNomes (url)?.Count == 2);
  V ("senha não aparece no arquivo", !System.Text.Encoding.UTF8.GetString (File.ReadAllBytes (Path.Combine (pasta, "roteador.bin"))).Contains ("Senha-certa"));
  var http = new HttpClient (new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true });
  string Modo (string m) => http.GetStringAsync (url + "/modo/" + m).Result;
  V ("sempre saiu do roteador", Modo ("ok") == "0");
  Modo ("ocupado");
  V ("alguém na página: espera e mantém a senha", r.LerNomes (url) is null && r.Erro!.Contains ("Logout") && r.Configurado);
  Modo ("estranho");
  V ("lista sem nomes: diz os campos e sai", r.LerNomes (url) is null && r.Erro!.Contains ("macaddr") && r.Configurado && Modo ("ok") == "0");
  V ("volta a funcionar e limpa o erro", r.LerNomes (url)?.Count == 2 && r.Erro is null);
  string[] um = ["AA-BB-CC-00-00-02", "AA-BB-CC-00-00-03"], dois = ["AA-BB-CC-00-00-04"];
  r.Cortar (url, um, true);
  V ("cortar: liga o filtro e põe os endereços", Modo ("filtro") == "on 2" && um.All (r.Bloqueados!.Contains));
  r.Cortar (url, um, true); r.Cortar (url, dois, true);
  V ("cortar de novo não repete", Modo ("filtro") == "on 3");
  r.Cortar (url, um, false);
  V ("liberar um não libera o outro", Modo ("filtro") == "on 1" && r.Bloqueados!.SetEquals (dois));
  r.Cortar (url, dois, false);
  V ("liberar o último desliga o filtro", Modo ("filtro") == "off 0");
  Modo ("teima");
  V ("roteador recusa ligar: avisa e não deixa sobra", Falha (() => r.Cortar (url, um, true)).Contains ("4004") && Modo ("filtro") == "off 0");
  Modo ("aceita"); Modo ("sobra");
  r.Cortar (url, dois, true);
  V ("sobra de corte incompleto é limpa", Modo ("filtro") == "on 1" && r.Bloqueados!.SetEquals (dois));
  r.Cortar (url, dois, false);
  Modo ("dormente");
  V ("lista de outros desligada: não mexe", Falha (() => r.Cortar (url, um, true)).Contains ("Não mexi") && Modo ("filtro") == "off 1");
  Modo ("branco");
  V ("filtro no modo permitidos: não mexe", Falha (() => r.Cortar (url, um, true)).Contains ("Não mexi") && Modo ("filtro") == "off 1");
  Modo ("tropeco");
  V ("tropeço do roteador: mantém a senha", r.LerNomes (url) is null && r.Configurado && r.LerNomes (url) is null && r.Configurado);
  V ("terceira recusa seguida: esquece", r.LerNomes (url) is null && !r.Configurado);
  Modo ("ok"); r.Conectar (url, "admin", "Senha-certa&1%");
  Modo ("trocou");
  V ("senha trocada: esquece, sem insistir", r.LerNomes (url) is null && !r.Configurado && r.LerNomes (url) is null && Modo ("tentativas") == "1");
  Modo ("ok"); r.Conectar (url, "admin", "Senha-certa&1%");
  File.WriteAllBytes (Path.Combine (pasta, "roteador.bin"), System.Security.Cryptography.ProtectedData.Protect (System.Text.Json.JsonSerializer.SerializeToUtf8Bytes (new Acesso ("admin", "Senha-certa&1%", "AA")), null, System.Security.Cryptography.DataProtectionScope.CurrentUser));
  Modo ("trocou");
  V ("certificado diferente: não manda a senha", r.LerNomes (url) is null && r.Erro!.Contains ("identidade") && Modo ("tentativas") == "0");
  Directory.Delete (pasta, true);
  Console.WriteLine (ruim == 0 ? "TUDO CERTO" : $"{ruim} FALHAS");
  return ruim;
}
