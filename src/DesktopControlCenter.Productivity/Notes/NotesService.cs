using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Productivity.Notes;

/// <summary>
/// Note editing rules on top of the repository: validation, autosave throttling
/// and search.
/// </summary>
/// <remarks>
/// Autosave is explicit rather than timer-based so that a note is never written
/// on every keystroke. The view model calls <see cref="SaveAsync"/> after a short
/// idle delay, and on focus loss or view change.
/// </remarks>
public sealed class NotesService
{
    /// <summary>Maximum accepted note body length.</summary>
    public const int MaxBodyLength = 200_000;

    private readonly INoteRepository _repository;
    private readonly ILogger<NotesService> _logger;

    /// <summary>Creates the service.</summary>
    /// <param name="repository">Note persistence.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public NotesService(INoteRepository repository, ILogger<NotesService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Loads every note.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    public Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _repository.GetAllAsync(cancellationToken);

    /// <summary>Searches notes by title or body.</summary>
    /// <param name="term">Search text.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    public Task<IReadOnlyList<Note>> SearchAsync(string term, CancellationToken cancellationToken = default) =>
        _repository.SearchAsync(term, cancellationToken);

    /// <summary>Creates a new, empty note.</summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<Note> CreateEmptyAsync(CancellationToken cancellationToken = default)
    {
        Note note = new()
        {
            Title = string.Empty,
            Body = string.Empty,
            CreatedAt = DateTimeOffset.UtcNow,
            ModifiedAt = DateTimeOffset.UtcNow,
        };

        Note created = await _repository.CreateAsync(note, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Created a new note.");
        return created;
    }

    /// <summary>
    /// Validates and saves a note. A blank note is rejected rather than stored,
    /// so the list never fills with empty rows.
    /// </summary>
    /// <param name="note">Note to save.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<OperationResult<bool>> SaveAsync(Note note, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(note);

        if (note.Body.Length > MaxBodyLength)
        {
            return OperationResult.Fail($"A note cannot exceed {MaxBodyLength:N0} characters.");
        }

        if (TextSanitizer.IsBlank(note.Title) && TextSanitizer.IsBlank(note.Body))
        {
            return OperationResult.Fail("A note needs a title or some content before it can be saved.");
        }

        if (note.Id == 0)
        {
            await _repository.CreateAsync(note, cancellationToken).ConfigureAwait(false);
            return OperationResult.Ok();
        }

        bool updated = await _repository.UpdateAsync(note, cancellationToken).ConfigureAwait(false);
        return updated
            ? OperationResult.Ok()
            : OperationResult.Fail("The note no longer exists.");
    }

    /// <summary>Deletes a note.</summary>
    /// <param name="id">Note identity.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        bool deleted = await _repository.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        if (deleted)
        {
            _logger.LogInformation("Deleted a note.");
        }

        return deleted;
    }

    /// <summary>Pins or unpins a note.</summary>
    /// <param name="note">Note to toggle.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<OperationResult<bool>> TogglePinAsync(Note note, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(note);

        note.IsPinned = !note.IsPinned;
        bool updated = await _repository.UpdateAsync(note, cancellationToken).ConfigureAwait(false);
        return updated ? OperationResult.Ok() : OperationResult.Fail("The note no longer exists.");
    }
}
