using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using DesktopControlCenter.Core.Common;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels;

/// <summary>
/// Base class for view models. Provides a guarded asynchronous runner so no view
/// model ever raises an unobserved task exception or blocks the dispatcher.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    private bool _isBusy;

    /// <summary>Creates the view model.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    protected ViewModelBase(ILogger logger) =>
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Logger used for non-fatal diagnostics.</summary>
    protected ILogger Logger { get; }

    /// <summary>True while a long-running operation is in progress.</summary>
    public bool IsBusy
    {
        get => _isBusy;
        protected set => SetProperty(ref _isBusy, value);
    }

    /// <summary>User-facing error message, or null when there is nothing to report.</summary>
    public string? ErrorMessage
    {
        get => _errorMessage;
        protected set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    private string? _errorMessage;

    /// <summary>True when <see cref="ErrorMessage"/> has content.</summary>
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>Sets a status message shown in the panel footer.</summary>
    public string? StatusMessage
    {
        get => _statusMessage;
        protected set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    private string? _statusMessage;

    /// <summary>True when <see cref="StatusMessage"/> has content.</summary>
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    /// <summary>Publishes a status message to the panel footer.</summary>
    /// <param name="message">Message to show, or null to clear it.</param>
    public void ReportStatus(string? message) => StatusMessage = message;

    /// <summary>Clears the current error.</summary>
    public void ClearError() => ErrorMessage = null;

    /// <summary>Called when the destination becomes visible.</summary>
    /// <param name="cancellationToken">Cancels the activation work.</param>
    public virtual Task ActivateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Called when the destination is left.</summary>
    public virtual Task DeactivateAsync() => Task.CompletedTask;

    /// <summary>
    /// Runs an asynchronous operation, converting failures into a displayed error
    /// instead of an unhandled exception.
    /// </summary>
    /// <param name="operation">Work to perform.</param>
    /// <param name="failureMessage">Message shown when the operation throws.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    protected async Task RunGuardedAsync(
        Func<CancellationToken, Task> operation,
        string failureMessage,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        try
        {
            ErrorMessage = null;
            await operation(cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // Cancellation is expected during navigation and shutdown.
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "{Message}", failureMessage);
            ErrorMessage = $"{failureMessage} {ex.Message}";
        }
    }

    /// <summary>Formats a byte count for display.</summary>
    /// <param name="bytes">Value to format.</param>
    protected static string FormatBytes(double? bytes) =>
        bytes is null ? "—" : ByteFormatter.FormatBytes(bytes.Value);

    /// <summary>Formats a percentage for display, or an em dash when unavailable.</summary>
    /// <param name="ratio">Value between 0 and 1.</param>
    protected static string FormatPercent(double? ratio) =>
        ratio is null ? "—" : ByteFormatter.FormatPercent(ratio.Value);
}
