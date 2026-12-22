using Android.App.Job;
using Android.Content;

namespace MinhaRede;

/// <summary>
///     Ronda em segundo plano, sem aviso fixo na barra: o Android acorda o app a cada 15 minutos (o mínimo que ele
///     permite), só no Wi-Fi, faz uma verificação e dorme de novo. Com o celular parado muito tempo, o próprio Android
///     espaça mais as rondas.
/// </summary>
[Service (Name = "br.minharede.app.Ronda", Permission = "android.permission.BIND_JOB_SERVICE", Exported = true)]
public sealed class Ronda : JobService
{
  private const int Id = 1;
  internal static DateTime Ate { get; private set; }

  internal static void Agendar (Context c)
  {
    var js = (JobScheduler)c.GetSystemService (JobSchedulerService)!;
    if (js.GetPendingJob (Id) is not null) return;
    var j = new JobInfo.Builder (Id, new ComponentName (c, Java.Lang.Class.FromType (typeof (Ronda))))
        .SetPeriodic (15 * 60 * 1000)!
        .SetRequiredNetworkType (NetworkType.Any)! // fora de casa, pelo 4G/5G e o Tailscale
        .SetPersisted (true)!
        .Build ()!;
    js.Schedule (j);
  }

  public override bool OnStartJob (JobParameters? p)
  {
    Task.Run (async () =>
    {
      try
      {
        Ate = DateTime.Now.AddSeconds (80);
        Atividade.Garantir (this);
        Atividade.Trocar (); // com o PC por perto, basta conversar com ele
        await Task.Delay (5000);
        Atividade.Garantir (this).VerificarJa ();
        await Task.Delay (TimeSpan.FromSeconds (75)); // uma volta completa, com os Decos
      }
      finally { JobFinished (p, false); }
    });
    return true;
  }

  public override bool OnStopJob (JobParameters? p) => true;
}
