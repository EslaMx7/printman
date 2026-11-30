using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;

namespace Printman.Desktop.Services;

/// <summary>
/// One-way signal from a second launch to the running instance: "show your main window".
/// The first instance opens the channel in <c>Main</c>, before Avalonia starts, and starts
/// accepting once the app can show a window. A signal that arrives in between waits in the
/// channel. The second instance signals and then exits.
/// </summary>
public interface ISecondInstanceChannel : IDisposable
{
    /// <summary>First instance. Reserves the channel. Returns false when it cannot, or another live instance owns it.</summary>
    bool TryOpenAsFirstInstance();

    /// <summary>First instance. Calls <paramref name="onSignal"/> on a background thread for every second launch.</summary>
    void StartAccepting(Action onSignal);

    /// <summary>Second instance. Returns true when the running instance got the signal.</summary>
    bool TrySignalFirstInstance();
}

/// <summary>Picks the channel for the running OS.</summary>
public static class SecondInstanceChannel
{
    public static ISecondInstanceChannel CreateForCurrentOs() =>
        OperatingSystem.IsWindows()
            ? new NamedEventSecondInstanceChannel()
            : new UnixSocketSecondInstanceChannel();
}

/// <summary>
/// Windows channel. A named, user-only, session-only <see cref="EventWaitHandle"/>. The first
/// instance waits on a background thread. The second instance sets the event.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class NamedEventSecondInstanceChannel(string name = NamedEventSecondInstanceChannel.DefaultName) : ISecondInstanceChannel
{
    public const string DefaultName = "Printman.Desktop.Show";

    private static readonly NamedWaitHandleOptions Options = new()
    {
        CurrentUserOnly = true,
        CurrentSessionOnly = true
    };

    private EventWaitHandle? _event;
    private readonly ManualResetEvent _stop = new(false);
    private Thread? _thread;
    private bool _disposed;

    public bool TryOpenAsFirstInstance()
    {
        try
        {
            _event = new EventWaitHandle(false, EventResetMode.AutoReset, name, Options, out _);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void StartAccepting(Action onSignal)
    {
        var handle = _event;
        if (handle is null || _thread is not null)
        {
            return;
        }

        _thread = new Thread(() =>
        {
            WaitHandle[] handles = [handle, _stop];
            while (WaitHandle.WaitAny(handles) == 0)
            {
                try
                {
                    onSignal();
                }
                catch
                {
                    // A failing handler must not stop later signals.
                }
            }
        })
        {
            IsBackground = true
        };
        _thread.Start();
    }

    public bool TrySignalFirstInstance()
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(name, Options, out var existing))
            {
                return false;
            }

            using (existing)
            {
                return existing.Set();
            }
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _stop.Set();
            _thread?.Join(TimeSpan.FromSeconds(1));
            _event?.Dispose();
            _stop.Dispose();
        }
        catch
        {
            // Ignore disposal errors on exit.
        }
    }
}

/// <summary>
/// Linux and macOS channel. A Unix domain socket in <c>$XDG_RUNTIME_DIR</c>, or in a user-only
/// folder under the temp path. A connection is the signal. The first instance accepts on a
/// background task. It removes the socket file on dispose and replaces a stale file at start.
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class UnixSocketSecondInstanceChannel : ISecondInstanceChannel
{
    public const string SocketFileName = "printman-desktop.sock";

    // sun_path holds 104 bytes on macOS and 108 on Linux, including the end byte.
    private const int MaxPathBytes = 100;

    private static readonly UnixFileMode UserOnlyFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private static readonly UnixFileMode UserOnlyFolder = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private readonly string? _path;
    private Socket? _listener;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private bool _disposed;

    /// <param name="path">The socket file. Null picks the default per-user path.</param>
    public UnixSocketSecondInstanceChannel(string? path = null)
    {
        _path = path ?? DefaultPath();
        if (_path is not null && Encoding.UTF8.GetByteCount(_path) > MaxPathBytes)
        {
            _path = null; // Too long for a socket address. The channel stays off.
        }
    }

    /// <summary>
    /// <c>$XDG_RUNTIME_DIR</c> is user-only by design. Without it, use a folder that only the
    /// current user can open. Returns null when no safe folder exists.
    /// </summary>
    public static string? DefaultPath()
    {
        try
        {
            var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            if (!string.IsNullOrEmpty(runtime) && Path.IsPathRooted(runtime) && Directory.Exists(runtime))
            {
                return Path.Combine(runtime, SocketFileName);
            }

            var user = new string(Environment.UserName.Where(char.IsLetterOrDigit).ToArray());
            var folder = Path.Combine(Path.GetTempPath(), "printman-" + (user.Length > 0 ? user : "user"));
            Directory.CreateDirectory(folder, UserOnlyFolder);
            if (File.GetUnixFileMode(folder) != UserOnlyFolder)
            {
                return null; // Another user made the folder, or its permissions are too open.
            }

            return Path.Combine(folder, SocketFileName);
        }
        catch
        {
            return null;
        }
    }

    public bool TryOpenAsFirstInstance()
    {
        if (_path is null)
        {
            return false;
        }

        Socket? socket = null;
        try
        {
            if (File.Exists(_path))
            {
                if (TryConnect(_path, TimeSpan.FromMilliseconds(500)))
                {
                    return false; // A live listener owns the path. Do not take it over.
                }

                File.Delete(_path); // Stale file from a crashed run.
            }

            socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Bind(new UnixDomainSocketEndPoint(_path));
            File.SetUnixFileMode(_path, UserOnlyFile);
            socket.Listen(8);
            _listener = socket;
            return true;
        }
        catch
        {
            socket?.Dispose();
            TryDelete(_path);
            return false;
        }
    }

    public void StartAccepting(Action onSignal)
    {
        var listener = _listener;
        if (listener is null || _loop is not null)
        {
            return;
        }

        var cts = _cts = new CancellationTokenSource();
        _loop = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                try
                {
                    using var client = await listener.AcceptAsync(cts.Token);
                    onSignal();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    await Task.Delay(100, CancellationToken.None);
                }
                catch
                {
                    // A failing handler must not stop later signals.
                }
            }
        });
    }

    public bool TrySignalFirstInstance() =>
        _path is not null && TryConnect(_path, TimeSpan.FromSeconds(1));

    private static bool TryConnect(string path, TimeSpan timeout)
    {
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            using var cts = new CancellationTokenSource(timeout);
            socket.ConnectAsync(new UnixDomainSocketEndPoint(path), cts.Token).AsTask().GetAwaiter().GetResult();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch
        {
            // Best effort.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _cts?.Cancel();
            _listener?.Dispose();
            _loop?.Wait(TimeSpan.FromSeconds(1));
            _cts?.Dispose();
        }
        catch
        {
            // Ignore disposal errors on exit.
        }

        if (_listener is not null && _path is not null)
        {
            TryDelete(_path); // Only the instance that bound the socket removes the file.
        }
    }
}
