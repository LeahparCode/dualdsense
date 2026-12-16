using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using DualDsense.Core.Updates;

namespace DualDsense.App.Updates;

public enum UpdateState
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Installing,
    Failed,
}

/// <summary>
/// Atualização automática pelas releases do GitHub: confere se há versão nova, baixa a edição certa
/// (leve ou completa), confere o SHA-256 publicado na release e troca o executável no lugar.
/// O Windows deixa renomear um .exe em uso: o atual vira ".old", o novo assume o nome e é aberto
/// com --restart (que fecha esta cópia). O ".old" é apagado na próxima abertura.
/// Todos os eventos chegam na thread da interface.
/// </summary>
public sealed class Updater : IDisposable
{
    /// <summary>Repositório onde as releases são publicadas (precisa ser público para baixar sem login).</summary>
    public const string Repository = "LeahparCode/dualdsense";

    private const string OldSuffix = ".old";
    private const string NewSuffix = ".new";
    private const string DownloadSuffix = ".download";

    private static readonly Lazy<HttpClient> Http = new(CreateClient);
    private readonly SynchronizationContext _ui;
    private CancellationTokenSource? _work;

    public Updater(SynchronizationContext ui) => _ui = ui;

    public static Version CurrentVersion { get; } =
        ReleaseInfo.Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0));

    /// <summary>Verdadeiro na edição completa (traz o .NET junto); a atualização baixa a mesma edição.</summary>
    public static bool IsFullEdition =>
#if SELF_CONTAINED
        true;
#else
        false;
#endif

    public UpdateState State { get; private set; } = UpdateState.Idle;

    /// <summary>Versão nova encontrada (quando <see cref="State"/> é Available, Downloading ou Installing).</summary>
    public ReleaseInfo? Release { get; private set; }

    /// <summary>Frase para mostrar na tela sobre o estado atual.</summary>
    public string Message { get; private set; } = string.Empty;

    /// <summary>Progresso do download, de 0 a 100.</summary>
    public int Progress { get; private set; }

    public bool Busy => State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;

    public DateTime? LastCheck { get; private set; }

    public event Action? Changed;

    /// <summary>Uma versão nova foi encontrada numa verificação automática.</summary>
    public event Action<ReleaseInfo>? UpdateFound;

    public string ReleasesPage => $"https://github.com/{Repository}/releases/latest";

    public async Task CheckAsync(bool automatic)
    {
        if (Busy)
        {
            return;
        }

        Set(UpdateState.Checking, "Procurando atualizações…");
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await Http.Value.SendAsync(request, cts.Token).ConfigureAwait(false);
            LastCheck = DateTime.Now;

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                Set(UpdateState.Failed, "Nenhuma versão publicada foi encontrada.");
                return;
            }

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                Set(UpdateState.Failed, "O GitHub limitou as consultas por agora. Tente de novo mais tarde.");
                return;
            }

            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
            var release = ReleaseInfo.ParseGitHub(json);
            if (release is null || !release.IsNewerThan(CurrentVersion))
            {
                Release = null;
                Set(UpdateState.UpToDate, $"Você está na versão mais recente (v{CurrentVersion.ToString(3)}).");
                return;
            }

            if (release.Asset(AssetName) is null || release.Asset(ReleaseInfo.ChecksumsAssetName) is null)
            {
                Release = null;
                Set(UpdateState.UpToDate, $"A versão v{release.Version.ToString(3)} ainda está sendo publicada. Tente daqui a pouco.");
                return;
            }

            Release = release;
            Set(UpdateState.Available, $"Nova versão disponível: v{release.Version.ToString(3)} (você tem a v{CurrentVersion.ToString(3)}).");
            if (automatic)
            {
                Post(() => UpdateFound?.Invoke(release));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            Set(UpdateState.Failed, automatic ? string.Empty : "Sem conexão com o GitHub agora. Confira a internet e tente de novo.");
        }
    }

    /// <summary>Baixa, confere e instala a versão encontrada; depois reabre o app já atualizado.</summary>
    public async Task InstallAsync()
    {
        if (Busy || Release is not { } release || Environment.ProcessPath is not { } exe)
        {
            return;
        }

        string dir = Path.GetDirectoryName(exe)!;
        if (!CanWrite(dir))
        {
            Set(UpdateState.Failed, "Não dá para gravar na pasta do DualDsense. Baixe a versão nova pela página de downloads.");
            return;
        }

        _work = new CancellationTokenSource();
        var token = _work.Token;
        string download = exe + DownloadSuffix;
        string fresh = exe + NewSuffix;
        try
        {
            Progress = 0;
            Set(UpdateState.Downloading, "Baixando a atualização…");

            var asset = release.Asset(AssetName)!;
            string sums = await Http.Value.GetStringAsync(release.Asset(ReleaseInfo.ChecksumsAssetName)!.DownloadUrl, token).ConfigureAwait(false);
            if (!ReleaseInfo.ParseChecksums(sums).TryGetValue(asset.Name, out string? expected))
            {
                throw new InvalidDataException("A release não traz a soma de verificação do arquivo.");
            }

            string actual = await DownloadAsync(asset, download, token).ConfigureAwait(false);
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("O arquivo baixado não confere com a release (SHA-256 diferente).");
            }

            Set(UpdateState.Installing, "Instalando…");
            if (asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var zip = ZipFile.OpenRead(download);
                var entry = zip.Entries.FirstOrDefault(e => string.Equals(e.Name, "DualDsense.exe", StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidDataException("O pacote não tem o DualDsense.exe.");
                entry.ExtractToFile(fresh, overwrite: true);
                zip.Dispose();
                File.Delete(download);
            }
            else
            {
                File.Move(download, fresh, overwrite: true);
            }

            if (new FileInfo(fresh).Length < 512 * 1024)
            {
                throw new InvalidDataException("O arquivo baixado está incompleto.");
            }

            Swap(exe, fresh);
            Set(UpdateState.Installing, $"Atualizado para a v{release.Version.ToString(3)}. Reabrindo…");
            Post(Program.Restart);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or
                                       UnauthorizedAccessException or InvalidDataException)
        {
            TryDelete(download);
            TryDelete(fresh);
            Set(UpdateState.Failed, token.IsCancellationRequested ? "Atualização cancelada." : $"Não foi possível atualizar: {ex.Message}");
        }
        finally
        {
            _work?.Dispose();
            _work = null;
        }
    }

    /// <summary>Apaga o executável antigo deixado pela última atualização (pode estar preso por alguns segundos).</summary>
    public static void CleanupAfterUpdate()
    {
        if (Environment.ProcessPath is not { } exe)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            foreach (string leftover in new[] { exe + OldSuffix, exe + NewSuffix, exe + DownloadSuffix })
            {
                for (int attempt = 0; attempt < 10 && File.Exists(leftover); attempt++)
                {
                    if (TryDelete(leftover))
                    {
                        break;
                    }

                    await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
                }
            }
        });
    }

    private static string AssetName => IsFullEdition ? ReleaseInfo.FullAssetName : ReleaseInfo.LightAssetName;

    private async Task<string> DownloadAsync(ReleaseAsset asset, string path, CancellationToken token)
    {
        using var response = await Http.Value.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        long total = response.Content.Headers.ContentLength ?? asset.Size;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
        await using (var target = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            var buffer = new byte[81920];
            long done = 0;
            int lastPercent = -1;
            int read;
            while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);
                done += read;
                int percent = total > 0 ? (int)Math.Min(100, done * 100 / total) : 0;
                if (percent != lastPercent)
                {
                    lastPercent = percent;
                    Progress = percent;
                    Set(UpdateState.Downloading, $"Baixando a atualização… {percent}%");
                }
            }
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    /// <summary>Troca o executável em uso pelo novo, desfazendo se algo der errado no meio.</summary>
    private static void Swap(string exe, string fresh)
    {
        string old = exe + OldSuffix;
        TryDelete(old);
        File.Move(exe, old, overwrite: true);
        try
        {
            File.Move(fresh, exe);
        }
        catch
        {
            File.Move(old, exe, overwrite: true);
            throw;
        }
    }

    private static bool CanWrite(string dir)
    {
        try
        {
            string probe = Path.Combine(dir, $".dualdsense-{Environment.ProcessId}.tmp");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DualDsense", CurrentVersion.ToString(3)));
        return client;
    }

    private void Set(UpdateState state, string message)
    {
        State = state;
        Message = message;
        Post(() => Changed?.Invoke());
    }

    private void Post(Action action) => _ui.Post(_ => action(), null);

    public void Dispose()
    {
        _work?.Cancel();
    }
}
