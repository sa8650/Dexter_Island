using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Productivity.Notes;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>Editable mirror of a <see cref="Note"/> bound to the editor.</summary>
public sealed partial class NoteEditorViewModel : ObservableObject
{
    private readonly NotesViewModel _owner;

    /// <summary>Creates an editor for a note.</summary>
    /// <param name="note">Note being edited.</param>
    /// <param name="owner">Owning view model that performs the save.</param>
    public NoteEditorViewModel(Note note, NotesViewModel owner)
    {
        Note = note ?? throw new ArgumentNullException(nameof(note));
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _title = note.Title;
        _body = note.Body;
    }

    /// <summary>Backing note.</summary>
    public Note Note { get; }

    /// <summary>Title text.</summary>
    public string Title
    {
        get => _title;
        set
        {
            if (SetProperty(ref _title, value))
            {
                IsDirty = true;
                _owner.ScheduleAutosave();
            }
        }
    }

    private string _title;

    /// <summary>Body text.</summary>
    public string Body
    {
        get => _body;
        set
        {
            if (SetProperty(ref _body, value))
            {
                IsDirty = true;
                OnPropertyChanged(nameof(CharacterCountText));
                _owner.ScheduleAutosave();
            }
        }
    }

    private string _body;

    /// <summary>True when there are unsaved edits.</summary>
    public bool IsDirty
    {
        get => _isDirty;
        private set => SetProperty(ref _isDirty, value);
    }

    private bool _isDirty;

    /// <summary>Character count hint.</summary>
    public string CharacterCountText => $"{Body.Length:N0} characters";

    /// <summary>Modified time caption.</summary>
    public string ModifiedText => $"Edited {Note.ModifiedAt.ToLocalTime():d MMM, HH:mm}";

    /// <summary>True when the note is pinned.</summary>
    public bool IsPinned => Note.IsPinned;

    /// <summary>Copies editor values back onto the note.</summary>
    public void ApplyToNote()
    {
        Note.Title = Title;
        Note.Body = Body;
    }

    /// <summary>Marks the editor clean after a successful save.</summary>
    public void MarkSaved()
    {
        IsDirty = false;
        OnPropertyChanged(nameof(ModifiedText));
        OnPropertyChanged(nameof(IsPinned));
    }
}

/// <summary>Quick notes with search, pinning and debounced autosave.</summary>
public sealed partial class NotesViewModel : ViewModels.ViewModelBase, IDisposable
{
    private readonly NotesService _notes;
    private CancellationTokenSource? _autosaveDelay;

    /// <summary>Creates the notes view model.</summary>
    /// <param name="notes">Notes service.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public NotesViewModel(NotesService notes, ILogger<NotesViewModel> logger)
        : base(logger)
    {
        _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    }

    /// <summary>Notes shown in the list.</summary>
    public ObservableCollection<Note> Notes { get; } = [];

    /// <summary>Editor for the selected note.</summary>
    public NoteEditorViewModel? Editor
    {
        get => _editor;
        private set
        {
            if (SetProperty(ref _editor, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(HasNoNotes));
                _selectedNote = value?.Note;
                OnPropertyChanged(nameof(SelectedNote));
            }
        }
    }

    private NoteEditorViewModel? _editor;

    /// <summary>Search text.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                OnPropertyChanged(nameof(IsSearching));
                _ = ReloadAsync();
            }
        }
    }

    private string _searchText = string.Empty;

    /// <summary>True when a note is open in the editor.</summary>
    public bool HasSelection => Editor is not null;

    /// <summary>
    /// True when the compact layout is showing the list instead of the editor.
    /// </summary>
    /// <remarks>
    /// At wide widths both panes are visible and this flag is ignored. At compact
    /// widths it decides which of the two fills the screen, which is what keeps
    /// the editor out of a 180 px column.
    /// </remarks>
    public bool IsCompactListVisible
    {
        get => _isCompactListVisible;
        set
        {
            if (SetProperty(ref _isCompactListVisible, value))
            {
                OnPropertyChanged(nameof(IsCompactEditorVisible));
            }
        }
    }

    private bool _isCompactListVisible = true;

    /// <summary>Inverse of <see cref="IsCompactListVisible"/> for the editor pane.</summary>
    public bool IsCompactEditorVisible => !IsCompactListVisible;

    /// <summary>
    /// Note currently highlighted in the list. Setting it opens that note.
    /// </summary>
    /// <remarks>
    /// This exists so selecting a row in the list is a plain two-way binding
    /// rather than a code-behind event handler.
    /// </remarks>
    public Note? SelectedNote
    {
        get => _selectedNote;
        set
        {
            if (SetProperty(ref _selectedNote, value) && value is not null)
            {
                _ = OpenNoteFromListAsync(value);
            }
        }
    }

    private Note? _selectedNote;

    /// <summary>
    /// Opens a note and switches the compact layout to the editor.
    /// </summary>
    /// <param name="note">Note to open.</param>
    [RelayCommand]
    public async Task OpenNoteFromListAsync(Note? note)
    {
        if (note is null)
        {
            return;
        }

        await OpenNote(note).ConfigureAwait(true);
        IsCompactListVisible = false;
    }

    /// <summary>Returns the compact layout to the list, saving first.</summary>
    [RelayCommand]
    public async Task ShowListAsync()
    {
        await SaveCurrentAsync().ConfigureAwait(true);
        IsCompactListVisible = true;
    }

    /// <summary>True when the list is empty.</summary>
    public bool HasNoNotes => Notes.Count == 0;

    /// <summary>True when the empty state is caused by an active search.</summary>
    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

    /// <inheritdoc />
    public override Task ActivateAsync(CancellationToken cancellationToken = default) =>
        ReloadAsync(cancellationToken);

    /// <inheritdoc />
    public override async Task DeactivateAsync()
    {
        await SaveCurrentAsync().ConfigureAwait(true);
        await base.DeactivateAsync().ConfigureAwait(true);
    }

    /// <summary>Reloads the note list from storage.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    [RelayCommand]
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        await RunGuardedAsync(
            async ct =>
            {
                await SaveCurrentAsync().ConfigureAwait(true);

                IReadOnlyList<Note> loaded = IsSearching
                    ? await _notes.SearchAsync(SearchText, ct).ConfigureAwait(true)
                    : await _notes.GetAllAsync(ct).ConfigureAwait(true);

                long keepId = Editor?.Note.Id ?? 0;

                Notes.Clear();
                foreach (Note note in loaded)
                {
                    Notes.Add(note);
                }

                OnPropertyChanged(nameof(HasNoNotes));

                Note? reselect = keepId == 0 ? null : Notes.FirstOrDefault(n => n.Id == keepId);
                Editor = reselect is not null
                    ? new NoteEditorViewModel(reselect, this)
                    : Notes.Count > 0
                        ? new NoteEditorViewModel(Notes[0], this)
                        : null;
            },
            "Notes could not be loaded.",
            cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Creates a new note and opens it.</summary>
    [RelayCommand]
    private async Task NewNote()
    {
        await RunGuardedAsync(
            async ct =>
            {
                await SaveCurrentAsync().ConfigureAwait(true);

                Note created = await _notes.CreateEmptyAsync(ct).ConfigureAwait(true);
                Notes.Insert(0, created);
                Editor = new NoteEditorViewModel(created, this);
                OnPropertyChanged(nameof(HasNoNotes));
            },
            "A new note could not be created.").ConfigureAwait(true);
    }

    /// <summary>Opens a note in the editor.</summary>
    /// <param name="note">Note to open.</param>
    [RelayCommand]
    private async Task OpenNote(Note? note)
    {
        if (note is null || ReferenceEquals(note, Editor?.Note))
        {
            return;
        }

        await SaveCurrentAsync().ConfigureAwait(true);
        Editor = new NoteEditorViewModel(note, this);
    }

    /// <summary>Deletes the note currently open in the editor.</summary>
    [RelayCommand]
    private async Task DeleteNote()
    {
        NoteEditorViewModel? editor = Editor;
        if (editor is null)
        {
            return;
        }

        await RunGuardedAsync(
            async ct =>
            {
                if (editor.Note.Id != 0)
                {
                    await _notes.DeleteAsync(editor.Note.Id, ct).ConfigureAwait(true);
                }

                Notes.Remove(editor.Note);
                Editor = Notes.Count > 0 ? new NoteEditorViewModel(Notes[0], this) : null;
                OnPropertyChanged(nameof(HasNoNotes));
                StatusMessage = "Note deleted";
            },
            "The note could not be deleted.").ConfigureAwait(true);
    }

    /// <summary>Pins or unpins the open note.</summary>
    [RelayCommand]
    private async Task TogglePin()
    {
        NoteEditorViewModel? editor = Editor;
        if (editor is null)
        {
            return;
        }

        await RunGuardedAsync(
            async ct =>
            {
                editor.ApplyToNote();
                OperationResult<bool> result = await _notes.TogglePinAsync(editor.Note, ct).ConfigureAwait(true);
                if (!result.IsSuccess)
                {
                    ErrorMessage = result.Error;
                    return;
                }

                await ReloadAsync(ct).ConfigureAwait(true);
            },
            "The pin state could not be changed.").ConfigureAwait(true);
    }

    /// <summary>Saves the note currently open in the editor.</summary>
    [RelayCommand]
    public async Task SaveCurrentAsync()
    {
        NoteEditorViewModel? editor = Editor;
        if (editor is null || !editor.IsDirty)
        {
            return;
        }

        editor.ApplyToNote();

        try
        {
            OperationResult<bool> result = await _notes.SaveAsync(editor.Note).ConfigureAwait(true);
            if (!result.IsSuccess)
            {
                ErrorMessage = result.Error;
                return;
            }

            editor.MarkSaved();
            StatusMessage = "Saved";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = "The note could not be saved. " + ex.Message;
        }
    }

    /// <summary>Schedules a debounced autosave after the user stops typing.</summary>
    public void ScheduleAutosave()
    {
        _autosaveDelay?.Cancel();
        _autosaveDelay?.Dispose();
        _autosaveDelay = new CancellationTokenSource();

        CancellationToken token = _autosaveDelay.Token;
        _ = AutosaveAfterDelayAsync(token);
    }

    /// <summary>Cancels a pending autosave and releases the timer source.</summary>
    public void Dispose()
    {
        _autosaveDelay?.Cancel();
        _autosaveDelay?.Dispose();
    }

    private async Task AutosaveAfterDelayAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(700), token).ConfigureAwait(true);
            await SaveCurrentAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // A newer keystroke superseded this save.
        }
    }
}
