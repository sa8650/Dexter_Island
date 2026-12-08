using System.Security.Cryptography;
using System.Text;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Keeps exactly one copy of the application running per user session.
/// </summary>
/// <remarks>
/// A named mutex provides the atomic "first instance" test, and a named event
/// lets a second process ask the first one to reveal itself. The names are
/// derived from the product name and the current user, so two Windows accounts
/// can each run their own copy and neither can block the other.
/// </remarks>
public sealed class SingleInstanceGuard : ISingleInstanceGuard
{
    private const string MutexPrefix = @"Local\DesktopControlCenter.SingleInstance.";
    private const string SignalPrefix = @"Local\DesktopControlCenter.Activate.";

    private readonly ILogger<SingleInstanceGuard> _logger;
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private readonly CancellationTokenSource _listenCancellation = new();
    private readonly string _mutexName;
    private readonly string _signalName;
    private Task? _listener;
    private bool _disposed;

    /// <summary>Creates the guard and immediately claims the mutex.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public SingleInstanceGuard(ILogger<SingleInstanceGuard> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        string userKey = CreateUserKey();
        _mutexName = MutexPrefix + userKey;
        _signalName = SignalPrefix + userKey;

        _mutex = new Mutex(initiallyOwned: true, _mutexName, out bool createdNew);
        IsFirstInstance = createdNew;
        _signal = new EventWaitHandle(false, EventResetMode.AutoReset, _signalName);

        if (!IsFirstInstance)
        {
            _logger.LogInformation("Another instance already owns the single-instance mutex.");
        }
    }

    /// <inheritdoc />
    public bool IsFirstInstance { get; }

    /// <inheritdoc />
    public event EventHandler? SecondInstanceAttempted;

    /// <inheritdoc />
    public void StartListening()
    {
        if (!IsFirstInstance || _listener is not null)
        {
            return;
        }

        _listener = Task.Run(() => ListenLoopAsync(_listenCancellation.Token));
    }

    /// <inheritdoc />
    public void SignalExistingInstance()
    {
        if (IsFirstInstance)
        {
            return;
        }

        try
        {
            _signal.Set();
        }
        catch (Exception ex) when (ex is ObjectDisposedException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not signal the running instance.");
        }
    }

    private async Task ListenLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                bool signalled = await Task.Run(() => _signal.WaitOne(TimeSpan.FromMilliseconds(500)), CancellationToken.None)
                    .ConfigureAwait(false);

                if (signalled && !cancellationToken.IsCancellationRequested)
                {
                    SecondInstanceAttempted?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private static string CreateUserKey()
    {
        string identity = $"{Environment.UserName}|{Environment.UserDomainName}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        return Convert.ToHexString(hash.AsSpan(0, 8));
    }

    /// <summary>Releases the mutex and stops listening.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _listenCancellation.Cancel();

        try
        {
            _listener?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
        }

        _listenCancellation.Dispose();
        _signal.Dispose();

        if (IsFirstInstance)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // The mutex was already released; nothing to do.
            }
        }

        _mutex.Dispose();
    }
}
