using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Sql;
using DezignBaillies.Services;

namespace DezignBaillies.ViewModels.Comparison;

/// <summary>The script that gives the chosen differences to a database. The user can change it, and the application never runs it.</summary>
public sealed class MigrationScriptViewModel(ITextFileStorage files, StatusService status) : INotifyPropertyChanged
{
    private string _text = "";
    private string _writtenText = "";
    private string? _savedText;
    private string? _error;
    private Func<string?>? _write;
    private string _nextSource = "";
    private string _nextTarget = "";
    private ISqlSyntax? _nextSyntax;
    private int _lastWriting;
    private int _lastCheck;
    private bool _isChecking;
    private bool _isWriting;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsOpen { get; set; }

    /// <summary>False when the module of the database cannot write a script.</summary>
    public bool IsAvailable { get; set; } = true;

    /// <summary>Name of the database that is the model of this text.</summary>
    public string Source { get; set; } = "";

    /// <summary>Name of the database on which this text must be run.</summary>
    public string Target { get; set; } = "";

    public string Title => $"Migration script to run on {Target}";

    /// <summary>Name proposed for the file, without extension.</summary>
    public string FileName => $"Migration {Source} {Target} {DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";

    /// <summary>The SQL dialect of the script, or null.</summary>
    public ISqlSyntax? Syntax { get; set; }

    /// <summary>The time without any typing before the syntax is checked.</summary>
    public TimeSpan CheckDelay { get; set; } = TimeSpan.FromMilliseconds(400);

    #region Text

    public string Text
    {
        get => _text;
        set
        {
            if (value == _text)
                return;

            _text = value;
            Checking = CheckAsync(CheckDelay);
            NotifyChange();
        }
    }

    public bool HasText => _text.Length > 0;

    private bool IsEdited => _text != _writtenText;

    public bool HasUnsavedChanges => IsOpen && IsEdited && _text != _savedText;

    /// <summary>The text of the user is kept, but it no longer matches the choices.</summary>
    public bool IsOutdated { get; set; }

    public bool CanWriteAgain => IsOutdated && _write is not null;

    public async Task OpenAsync(string source, string target, ISqlSyntax? syntax, Func<string?>? write)
    {
        IsOpen = true;
        await TakeAsync(source, target, syntax, write);
    }

    /// <summary>Follows the choices of the user. A text that the user changed stays.</summary>
    /// <param name="write">Null when there is nothing to write.</param>
    public async Task TakeAsync(string source, string target, ISqlSyntax? syntax, Func<string?>? write)
    {
        if (!IsOpen)
            return;

        (_nextSource, _nextTarget, _nextSyntax, _write) = (source, target, syntax, write);
        if (IsEdited)
        {
            IsOutdated = true;
            NotifyChange();
            return;
        }

        Syntax = syntax;
        await WriteAsync();
    }

    /// <summary>Replaces the text of the user.</summary>
    public async Task WriteAgainAsync()
    {
        if (!CanWriteAgain)
            return;

        _writtenText = _text;
        Syntax = _nextSyntax;
        await WriteAsync();
    }

    private async Task WriteAsync()
    {
        var request = ++_lastWriting;
        var write = _write;
        _isWriting = true;
        NotifyChange();
        string? text = null;
        string? error = null;
        try
        {
            // The script of a large database takes time.
            text = write is null ? "" : await Task.Run(write);
        }
        catch (Exception exception)
        {
            error = $"The script could not be written: {exception.Message}";
        }

        if (request != _lastWriting || !IsOpen)
            return;

        _isWriting = false;
        if (IsEdited)
        {
            // The user typed in the meantime.
            IsOutdated = true;
            NotifyChange();
            return;
        }

        IsOutdated = false;
        IsAvailable = text is not null || error is not null;
        _error = error;
        (Source, Target) = (_nextSource, _nextTarget);
        _text = _writtenText = text ?? "";
        Checking = CheckAsync(TimeSpan.Zero);
        NotifyChange();
    }

    public void Close()
    {
        _lastWriting++;
        _lastCheck++;
        IsOpen = IsOutdated = _isWriting = _isChecking = false;
        IsAvailable = true;
        _text = _writtenText = "";
        _savedText = _error = null;
        _write = null;
        Errors = [];
        NotifyChange();
    }

    /// <returns>The reason of the failure, or null when the file is written.</returns>
    public async Task<string?> SaveAsync(string path)
    {
        try
        {
            var text = _text;
            await files.SaveAsync(path, text, Syntax?.ScriptEncoding ?? new UTF8Encoding(false));
            _savedText = text;
            status.Show($"Script saved to \"{Path.GetFileName(path)}\".");
            NotifyChange();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return "Access to this file or folder is denied.";
        }
        catch (IOException error)
        {
            return error.Message;
        }
    }

    #endregion

    #region Syntax

    /// <summary>The errors of the whole text, or null when the module cannot check it.</summary>
    public IList<ISqlError>? Errors { get; set; } = [];

    public bool HasErrors => Errors?.Count > 0;

    /// <summary>The last check of the syntax.</summary>
    public Task Checking { get; set; } = Task.CompletedTask;

    /// <summary>A correct syntax does not prove that the script works, so the text never tells it.</summary>
    public string State
    {
        get
        {
            if (_isWriting)
                return "Writing the script...";
            if (_error is not null)
                return _error;
            if (!IsAvailable)
                return "A script cannot be written yet for this type of database.";
            if (!HasText)
                return "No difference is chosen.";
            if (_isChecking)
                return "Checking the syntax...";
            return Errors switch
            {
                null => "The syntax cannot be checked for this type of database.",
                { Count: 0 } => "No syntax error found. Try the script on a copy of the database first.",
                { Count: 1 } => $"Syntax error, line {Errors[0].Line}: {Errors[0].Message}",
                _ => $"{Errors.Count} syntax errors. The first one, line {Errors[0].Line}: {Errors[0].Message}"
            };
        }
    }

    private async Task CheckAsync(TimeSpan delay)
    {
        var request = ++_lastCheck;
        var (text, syntax) = (_text, Syntax);
        _isChecking = text.Length > 0;

        // They would underline the wrong words of the new text.
        Errors = [];
        if (!_isChecking)
            return;

        await Task.Delay(delay);
        if (request != _lastCheck)
            return;

        IList<ISqlError>? errors = null;
        string? failure = null;
        try
        {
            errors = await Task.Run(() => syntax?.Check(text));
        }
        catch (Exception exception)
        {
            failure = $"The syntax could not be checked: {exception.Message}";
        }

        if (request != _lastCheck)
            return;

        _isChecking = false;
        _error = failure;
        Errors = errors;
        NotifyChange();
    }

    #endregion

    // An empty name means all the properties.
    private void NotifyChange() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
}
