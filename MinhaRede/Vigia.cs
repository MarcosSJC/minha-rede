using System.Text.Json;
using System.Text.Json.Serialization;

namespace MinhaRede;

[JsonConverter (typeof (JsonStringEnumConverter<Estado>))]
internal enum Estado { Novo, Meu, Visita, NaoConheco }

/// <summary>Ficha de um aparelho. Continua a mesma quando o IP muda.</summary>
internal sealed class Ficha
{
  public string Id { get; set; } = Guid.NewGuid ().ToString ("N")[..10];
  public List<string> Macs { get; set; } = [];
  public string? Nome { get; set; }
  public string? Tipo { get; set; }
  public string? Dono { get; set; }
  public string? Comodo { get; set; }
  public Estado Estado { get; set; }
  public DateTime Primeira { get; set; }
  public DateTime Ultima { get; set; }
  public string Ip { get; set; } = "";
  public bool Presente { get; set; }
  public int Faltas { get; set; }
  public bool JaEstava { get; set; }
  public Palpite? Palpite { get; set; }
  public string? MesmoQue { get; set; }
  public DateTime? AvisadoEm { get; set; }
  /// <summary>Entrou depois do censo e ainda não gerou aviso.</summary>
  public bool FaltaAvisar { get; set; }
  /// <summary>O que o aparelho já disse de si. Guardado para não se perder ao fechar o app.</summary>
  public Pistas? Pistas { get; set; }
  public bool AlarmeEntrar { get; set; }
  public bool AlarmeSair { get; set; }
  /// <summary>Se este aparelho mostra que o dono está em casa. Vazio: o app decide (só celular).</summary>
  public bool? ContaPessoa { get; set; }
  /// <summary>Períodos em que respondeu, dos últimos 14 dias.</summary>
  public List<Periodo> Sessoes { get; set; } = [];
  /// <summary>Quando você mudou o cadastro (nome, dono, cômodo, tipo, alarmes) pela última vez: vale o mais novo entre PC e celular.</summary>
  public DateTime? Editado { get; set; }

  /// <summary>O último Deco (ou cabo) em que os Decos viram este aparelho. Continua guardado depois que ele sai.</summary>
  public UltimaLigacao? UltimaLigacao { get; set; }

  [JsonIgnore] public string NomeVisivel => Nome ?? Palpite?.Nome ?? "Aparelho sem nome";
  [JsonIgnore] public string TipoVisivel => Tipo ?? Palpite?.Tipo ?? "outro";
  [JsonIgnore] public bool Conta => !DeRede && (ContaPessoa ?? TipoVisivel == "celular"
      && !System.Text.RegularExpressions.Regex.IsMatch (NomeVisivel, @"ipad|tablet|\btab\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
  [JsonIgnore] public bool DeRede => TipoVisivel is "roteador" or "deco";
  /// <summary>Celular e relógio dormem: ficam conectados sem responder por bastante tempo.</summary>
  [JsonIgnore] public bool Dorme => TipoVisivel is "celular" or "relogio" or "leitor";
}

internal sealed record UltimaLigacao (string? Deco, bool Cabo, string? Banda, bool Visitas, DateTime Quando);

internal sealed class Periodo
{
  public DateTime De { get; set; }
  public DateTime Ate { get; set; }

  /// <summary>Falha curta não separa períodos: aparelhos perdem uma resposta ou outra.</summary>
  internal static void Marcar (List<Periodo> l, DateTime agora)
  {
    if (l.Count > 0 && agora - l[^1].Ate <= TimeSpan.FromMinutes (4)) l[^1].Ate = agora;
    else l.Add (new Periodo { De = agora, Ate = agora });
    l.RemoveAll (p => agora - p.Ate > TimeSpan.FromDays (14));
  }
}

internal sealed class Dados
{
  public string? RoteadorMac { get; set; }
  /// <summary>Alarme quando entra um aparelho nunca visto.</summary>
  public bool AlarmeNovo { get; set; } = true;
  /// <summary>Quando o app esteve vigiando. Fora disso, ausência não quer dizer nada.</summary>
  public List<Periodo> Vigias { get; set; } = [];
  /// <summary>Avisar quando a internet cair e voltar.</summary>
  public bool AlarmeInternet { get; set; }
  public List<Periodo> VigiasInternet { get; set; } = [];
  /// <summary>Quedas dos últimos 90 dias.</summary>
  public List<Queda> Quedas { get; set; } = [];
  /// <summary>As internets da casa (o roteador pode ter mais de uma).</summary>
  public List<Saida> Saidas { get; set; } = [];
  /// <summary>Nome que você deu a cada porta de internet do roteador (WAN1, WAN2…).</summary>
  public Dictionary<string, string> NomesWan { get; set; } = [];
  public DateTime? UltimaBoa { get; set; }
  /// <summary>O que a tela mostra: cinza com 5 min sem responder (nem aos Decos), igual ao gráfico. O registro de saída espera a confirmação.</summary>
  internal bool Online (Ficha f) => f.Presente && !(f.Faltas > 1 && UltimaBoa - f.Ultima >= TimeSpan.FromMinutes (5));
  public List<Ficha> Fichas { get; set; } = [];
  /// <summary>MACs com a internet cortada, da última vez que o roteador disse.</summary>
  public HashSet<string> Cortados { get; set; } = [];
}

internal sealed record Evento (DateTime Hora, string Texto);

internal sealed record Aviso (string Titulo, string Texto);

internal sealed record Pessoa (string Nome, bool EmCasa, bool Visita, DateTime Visto);

/// <summary>Regras: quem é novo, quem saiu, quando avisar. Não toca na rede, por isso dá para testar.</summary>
internal sealed class Vigia (Dados dados)
{
  private const int FaltasFixo = 5;
  internal static readonly TimeSpan EsperaMovel = TimeSpan.FromMinutes (30);
  /// <summary>Se os Decos também dizem que ele não está no Wi-Fi, não precisa da meia hora.</summary>
  internal static readonly TimeSpan EsperaDecos = TimeSpan.FromMinutes (5);
  /// <summary>Com alarme ligado, o app conclui mais cedo que o aparelho saiu.</summary>
  private static readonly TimeSpan EsperaAlarme = TimeSpan.FromMinutes (3);

  private readonly List<DateTime> _novosAvisados = [];
  private DateTime _resumoAte;
  private readonly List<Aviso> _alarmes = [];
  private bool _primeiroCiclo = true;

  internal Dados Dados => dados;
  internal List<Evento> Eventos { get; } = [];
  /// <summary>Só a primeiríssima varredura é silenciosa: nela, todos são novos.</summary>
  internal bool Censo { get; private set; } = dados.Fichas.Count == 0;

  internal Ficha? Achar (string mac) => dados.Fichas.Find (f => f.Macs.Contains (mac));

  /// <summary>Celular ou relógio dormindo não responde, mas o Deco ainda o vê no Wi-Fi: conta como presente.</summary>
  internal void SomarDecos (Dictionary<string, string> macs, IReadOnlyCollection<string> noDeco)
  {
    foreach (var f in dados.Fichas.Where (f => f.Dorme && !f.Macs.Any (macs.ContainsKey)))
      if (f.Macs.LastOrDefault (noDeco.Contains) is { } m) macs[m] = f.Ip;
  }

  private readonly Dictionary<string, int> _semDeco = [];

  /// <summary>Conta em quantas leituras seguidas dos Decos cada celular não apareceu. Leitura vazia não prova nada.</summary>
  internal void LeituraDosDecos (IReadOnlyCollection<string> noDeco)
  {
    if (noDeco.Count == 0) return;
    foreach (var f in dados.Fichas.Where (f => f.Dorme))
      _semDeco[f.Id] = f.Macs.Any (noDeco.Contains) ? 0 : _semDeco.GetValueOrDefault (f.Id) + 1;
  }

  private bool ForaDosDecos (Ficha f, DateTime agora) => f.Dorme && _semDeco.GetValueOrDefault (f.Id) >= 2 && agora - f.Ultima >= EsperaDecos;

  /// <summary>Uma varredura válida (o roteador respondeu). Devolve os MACs que nunca tinham aparecido.</summary>
  internal List<string> Presenca (Dictionary<string, string> macs, HashSet<string> destePc, string roteador, DateTime agora)
  {
    var novos = new List<string> ();
    var vistas = new HashSet<Ficha> ();
    // O programa ficou fechado: o que mudou nesse tempo não vira uma chuva de "apareceu" e "sem resposta".
    if (_primeiroCiclo)
      foreach (var f in dados.Fichas.Where (f => agora - f.Ultima > EsperaMovel)) f.Presente = false;
    foreach (var (mac, ip) in macs.OrderBy (m => m.Value.Length).ThenBy (m => m.Value, StringComparer.Ordinal))
    {
      var meu = destePc.Contains (mac);
      var f = Achar (mac) ?? (meu ? dados.Fichas.Find (x => x.Macs.Any (destePc.Contains)) : null);
      if (f is null)
      {
        f = new Ficha { Primeira = agora, Ultima = agora, Presente = true, JaEstava = _primeiroCiclo, Estado = meu || mac == roteador ? Estado.Meu : Estado.Novo };
        f.FaltaAvisar = f.Estado == Estado.Novo && !Censo;
        dados.Fichas.Add (f);
        novos.Add (mac);
      }
      if (!f.Macs.Contains (mac)) f.Macs.Add (mac);
      if (!vistas.Add (f)) continue;
      if (!f.Presente)
      {
        var fora = agora - f.Ultima;
        f.Presente = true;
        if (f.Estado == Estado.Visita && fora > TimeSpan.FromDays (7)) { f.Estado = Estado.Novo; f.FaltaAvisar = !Censo; }
        if (!_primeiroCiclo) Registrar (agora, f.Estado == Estado.NaoConheco ? "Aparelho não reconhecido voltou" : $"{f.NomeVisivel} apareceu");
        if (!_primeiroCiclo && f.AlarmeEntrar)
          _alarmes.Add (new ($"{f.NomeVisivel} conectou", $"Entrou às {agora:HH\\hmm}. Antes disso, respondeu pela última vez {Quando (f.Ultima, agora)}."));
        else if (f.Estado == Estado.NaoConheco && fora >= TimeSpan.FromHours (1) && (f.AvisadoEm is null || agora - f.AvisadoEm >= TimeSpan.FromDays (1)))
          f.FaltaAvisar = true;
      }
      f.Ip = ip;
      f.Ultima = agora;
      f.Faltas = 0;
      Periodo.Marcar (f.Sessoes, agora);
    }
    foreach (var f in dados.Fichas.Where (f => f.Presente && !vistas.Contains (f)))
    {
      f.Faltas++;
      var movel = f.TipoVisivel is "celular" or "relogio" or "leitor" or "notebook" or "outro" || f.Palpite is null;
      if (f.AlarmeEntrar || f.AlarmeSair ? f.Faltas > 1 && agora - f.Ultima >= EsperaAlarme : movel ? f.Faltas > 1 && (agora - f.Ultima >= EsperaMovel || ForaDosDecos (f, agora)) : f.Faltas >= FaltasFixo)
      {
        f.Presente = false;
        Registrar (agora, $"{f.NomeVisivel} saiu (última resposta {Quando (f.Ultima, agora)}{Onde (f)})");
        if (f.AlarmeSair) _alarmes.Add (new ($"{f.NomeVisivel} desconectou", $"Respondeu pela última vez {Quando (f.Ultima, agora)}."));
      }
    }
    Periodo.Marcar (dados.Vigias, agora);
    Censo = false;
    dados.UltimaBoa = agora;
    _primeiroCiclo = false;
    return novos;
  }

  /// <summary>Onde estava ligado antes de sair; só se a leitura é desta última vez em que esteve conectado.</summary>
  private static string Onde (Ficha f) =>
      f.UltimaLigacao is { Deco: { } d } u && (f.Sessoes.Count == 0 || u.Quando >= f.Sessoes[^1].De.AddMinutes (-1)) ? $", no Deco {SemDeco (d)}" : "";

  internal static string SemDeco (string n) => System.Text.RegularExpressions.Regex.Replace (n, @"^deco\s*[-–:]\s*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

  internal void Identificar (string mac, Palpite p)
  {
    if (Achar (mac) is not { } f) return;
    if (f.Palpite is null || p.Certeza >= f.Palpite.Certeza)
      f.Palpite = p with { Unico = p.Unico ?? f.Palpite?.Unico, Anunciado = p.Anunciado ?? f.Palpite?.Anunciado };
    if (f.Estado != Estado.Novo) return;
    // Sugere, nunca junta sozinho: mesmo número ou nome, e o antigo não respondeu desde que o novo apareceu.
    f.MesmoQue = dados.Fichas.Find (x => x != f && x.Estado is Estado.Meu or Estado.Visita && x != f && x.Ultima < f.Primeira && x.Palpite is { } o
        && (o.Unico is not null && o.Unico == f.Palpite!.Unico || o.Anunciado is not null && o.Anunciado == f.Palpite!.Anunciado))?.Id;
  }

  internal List<Aviso> Avisos (DateTime agora)
  {
    var fila = dados.Fichas.Where (f => f.FaltaAvisar && f.Presente).ToList ();
    var r = _alarmes.ToList ();
    _alarmes.Clear ();
    foreach (var f in fila) { f.FaltaAvisar = false; f.AvisadoEm = agora; }
    foreach (var f in fila.Where (f => f.Estado == Estado.NaoConheco))
      r.Add (new ("Aparelho não reconhecido voltou", $"O aparelho que você marcou como \"Não conheço\" entrou às {agora:HH\\hmm}."));

    var novos = fila.Where (f => f.Estado == Estado.Novo && dados.AlarmeNovo).ToList ();
    _novosAvisados.RemoveAll (t => agora - t > TimeSpan.FromMinutes (10));
    _novosAvisados.AddRange (novos.Select (_ => agora));
    if (novos.Count == 0 || agora < _resumoAte) return r;
    if (_novosAvisados.Count >= 3)
    {
      _resumoAte = agora.AddMinutes (10);
      r.Add (new ($"{_novosAvisados.Count} aparelhos novos na rede", "Entraram nos últimos 10 minutos. Clique para conferir."));
      return r;
    }
    foreach (var f in novos)
    {
      var h = f.Primeira.Date == agora.Date && !f.JaEstava ? $"{f.Primeira:HH\\hmm}" : $"{agora:HH\\hmm}";
      var fab = Identificacao.Fabricante (f.Macs[0]);
      var mesmo = dados.Fichas.Find (x => x.Id == f.MesmoQue);
      r.Add (mesmo is not null ? new ("Pode ser um aparelho seu", $"O que entrou às {h} se apresenta como \"{f.NomeVisivel}\". É o mesmo?")
          : new (f.Palpite is { Certeza: > 1 } ? $"Aparelho novo: {f.NomeVisivel}" : "Aparelho novo na rede", f.JaEstava ? $"Já estava conectado quando comecei a vigiar, às {h}. É de alguém da casa?"
          : fab is not null ? $"Entrou um aparelho da {fab} às {h}. É seu?"
          : Identificacao.Privado (f.Macs[0]) ? $"Entrou um aparelho com endereço privado às {h}. É comum em celulares. É de alguém da casa?"
          : $"Entrou um aparelho às {h} e não consegui descobrir o que é. Quer ver?"));
    }
    return r;
  }

  internal void Juntar (string id, string com)
  {
    var a = dados.Fichas.Find (f => f.Id == id);
    var b = dados.Fichas.Find (f => f.Id == com);
    if (a is null || b is null || a == b) return;
    b.Macs = b.Macs.Union (a.Macs).ToList ();
    if (a.Ultima >= b.Ultima) (b.Ultima, b.Ip, b.Palpite) = (a.Ultima, a.Ip, a.Palpite ?? b.Palpite);
    if (a.UltimaLigacao is { } ul && (b.UltimaLigacao is null || ul.Quando > b.UltimaLigacao.Quando)) b.UltimaLigacao = ul;
    b.Presente |= a.Presente;
    b.Pistas = a.Pistas ?? b.Pistas;
    b.AlarmeEntrar |= a.AlarmeEntrar;
    b.AlarmeSair |= a.AlarmeSair;
    b.ContaPessoa ??= a.ContaPessoa;
    b.Sessoes = b.Sessoes.Concat (a.Sessoes).OrderBy (s => s.De).ToList ();
    b.Faltas = 0;
    dados.Fichas.Remove (a);
  }

  /// <summary>Quem está em casa, pelo celular de cada um. Visita só aparece enquanto está presente.</summary>
  internal List<Pessoa> Pessoas () => dados.Fichas
      .Where (f => f.Conta && f.Estado is Estado.Meu or Estado.Visita && !string.IsNullOrWhiteSpace (f.Dono))
      .GroupBy (f => f.Dono!.Trim (), StringComparer.CurrentCultureIgnoreCase)
      .Select (g => new Pessoa (g.Key, g.Any (dados.Online), g.All (f => f.Estado == Estado.Visita), g.Max (f => f.Ultima)))
      .Where (p => p.EmCasa || !p.Visita)
      .OrderBy (p => p.Visita).ThenBy (p => p.Nome, StringComparer.CurrentCultureIgnoreCase).ToList ();

  /// <summary>Cadastro perdido: traz de volta o que estava na cópia.</summary>
  internal void Recuperar (Dados c, DateTime agora)
  {
    dados.Fichas.AddRange (c.Fichas);
    (dados.AlarmeNovo, dados.AlarmeInternet) = (c.AlarmeNovo, c.AlarmeInternet);
    if (dados.Saidas.Count == 0) dados.Saidas.AddRange (c.Saidas);
    Registrar (agora, $"Recuperei {c.Fichas.Count} aparelhos da cópia no OneDrive");
  }

  private static string Quando (DateTime d, DateTime agora) =>
      (d.Date == agora.Date ? "" : d.Date == agora.Date.AddDays (-1) ? "ontem " : $"em {d:dd/MM} ") + $"às {d:HH\\hmm}";

  internal void Registrar (DateTime h, string texto) => Eventos.Add (new (h, texto));
}

/// <summary>Arquivos em %APPDATA%\MinhaRede, fora do OneDrive.</summary>
internal sealed class Arquivos (string pasta)
{
  private static readonly JsonSerializerOptions Op = new () { WriteIndented = true };
  private string Principal => Path.Combine (pasta, "aparelhos.json");

  internal string Pasta => pasta;

  internal Dados Ler ()
  {
    foreach (var a in new[] { Principal, Principal + ".anterior" })
      try
      {
        if (File.Exists (a) && JsonSerializer.Deserialize<Dados> (File.ReadAllText (a)) is { } d) return d;
      }
      catch (Exception e) when (e is JsonException or IOException) { /* arquivo cortado por desligamento: usa o anterior */ }
    return new Dados ();
  }

  internal void Gravar (Dados d)
  {
    Directory.CreateDirectory (pasta);
    var tmp = Principal + ".novo";
    using (var s = new FileStream (tmp, FileMode.Create))
    {
      JsonSerializer.Serialize (s, d, Op);
      s.Flush (true);
    }
    if (File.Exists (Principal)) File.Replace (tmp, Principal, Principal + ".anterior");
    else File.Move (tmp, Principal);
  }

  internal void Anotar (IEnumerable<Evento> ev)
  {
    Directory.CreateDirectory (pasta);
    foreach (var g in ev.GroupBy (e => $"eventos-{e.Hora:yyyy-MM}.jsonl"))
      File.AppendAllLines (Path.Combine (pasta, g.Key), g.Select (e => JsonSerializer.Serialize (e)));
  }

  /// <summary>Últimos 7 dias, do mais novo para o mais velho. Apaga os meses com mais de 90 dias.</summary>
  internal List<Evento> LerEventos (DateTime agora)
  {
    var r = new List<Evento> ();
    if (!Directory.Exists (pasta)) return r;
    foreach (var a in Directory.GetFiles (pasta, "eventos-*.jsonl"))
      if (string.CompareOrdinal (Path.GetFileName (a), $"eventos-{agora.AddDays (-90):yyyy-MM}.jsonl") < 0) File.Delete (a);
      else
        foreach (var l in File.ReadLines (a))
          try { if (JsonSerializer.Deserialize<Evento> (l) is { } e && e.Hora > agora.AddDays (-7)) r.Add (e); } catch (JsonException) { /* linha cortada */ }
    return r.OrderByDescending (e => e.Hora).Take (300).ToList ();
  }
}
