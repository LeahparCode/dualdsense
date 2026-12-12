using System.Text;
using DualDsense.Core.GameBridge;

namespace DualDsense.App.Bridge;

/// <summary>
/// Modo "arquivo de texto" do DualSenseX 1.x: o jogo reescreve um .txt (às vezes a cada frame)
/// e nós lemos quando ele muda. Usamos verificação leve da data de modificação (20x por segundo)
/// em vez de FileSystemWatcher, que perde eventos com arquivos reescritos tão rápido.
/// </summary>
public sealed class TextFileBridge : IDisposable
{
    private readonly Action<GameCommand> _dispatch;
    private readonly System.Threading.Timer _timer;
    private DateTime _lastWrite;
    private long _lastLength = -1;
    private string _lastText = string.Empty;
    private int _busy;

    public TextFileBridge(string filePath, string? gameName, Action<GameCommand> dispatch)
    {
        FilePath = Path.GetFullPath(filePath);
        GameName = string.IsNullOrWhiteSpace(gameName) ? Path.GetFileNameWithoutExtension(filePath) : gameName.Trim();
        _dispatch = dispatch;
        _timer = new System.Threading.Timer(_ => Poll(), null, 0, 50);
    }

    public string FilePath { get; }
    public string GameName { get; }
    public DateTime? LastUpdateAt { get; private set; }

    public event Action? Updated;

    private void Poll()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            var info = new FileInfo(FilePath);
            if (!info.Exists)
            {
                return;
            }

            if (info.LastWriteTimeUtc == _lastWrite && info.Length == _lastLength)
            {
                return;
            }

            string text;
            using (var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                text = reader.ReadToEnd();
            }

            _lastWrite = info.LastWriteTimeUtc;
            _lastLength = info.Length;
            if (text == _lastText)
            {
                return;
            }

            _lastText = text;
            foreach (var command in TextFileProtocol.Parse(text))
            {
                _dispatch(command);
            }

            LastUpdateAt = DateTime.Now;
            Updated?.Invoke();
        }
        catch (IOException)
        {
            // O jogo está escrevendo agora; tentamos na próxima volta.
        }
        catch (UnauthorizedAccessException)
        {
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    public void Dispose() => _timer.Dispose();
}
