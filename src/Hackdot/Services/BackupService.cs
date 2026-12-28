using Hackdot.Core.Services.Saving;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace Hackdot.Services;

/// <summary>Saves everything the player has to a file, and puts it back – see <see cref="Backup"/>.</summary>
public sealed class BackupService(IJSRuntime js, IPlayerStorage storage, GameService game)
{
    /// <summary>What is on this device right now.</summary>
    public SaveSummary Current => Backup.From(storage, DateTimeOffset.Now).Summarize(game.State.Catalog);

    /// <summary>Downloads the file. Returns its name, or <c>null</c> if the browser refused.</summary>
    public async Task<string?> ExportAsync()
    {
        var now = DateTimeOffset.Now;
        var name = Backup.FileName(now);

        try
        {
            await js.InvokeVoidAsync("hackdotBackup.save", name, Backup.From(storage, now).Serialize());
            return name;
        }
        catch (JSException)
        {
            return null;
        }
    }

    /// <summary>Reads a file the player picked. Nothing is changed until <see cref="ImportAsync"/>.</summary>
    public async Task<(Backup? Backup, BackupProblem Problem)> ReadAsync(IBrowserFile file)
    {
        try
        {
            if (file.Size > Backup.MaxFileSize)
            {
                return (null, BackupProblem.NotABackup);
            }

            using var reader = new StreamReader(file.OpenReadStream(Backup.MaxFileSize));
            var backup = Backup.Parse(await reader.ReadToEndAsync(), game.State.Catalog, out var problem);
            return (backup, problem);
        }
        catch (Exception ex) when (ex is IOException or JSException)
        {
            return (null, BackupProblem.Damaged);
        }
    }

    public SaveSummary Summarize(Backup backup) => backup.Summarize(game.State.Catalog);

    /// <summary>Replaces what is on this device and starts the game again. Returns <c>false</c> if it didn't fit.</summary>
    public async Task<bool> ImportAsync(Backup backup)
    {
        if (!backup.Restore(storage))
        {
            return false;
        }

        await RestartAsync();
        return true;
    }

    /// <summary>Forgets the missions, flags, mails and points – not the notes, the name or the settings.</summary>
    public async Task ResetProgressAsync()
    {
        storage.Remove(SaveKeys.Progress);
        await RestartAsync();
    }

    /// <summary>Everything is read when the game starts, so starting again is the safe way to change it all at once.</summary>
    private async Task RestartAsync() => await js.InvokeVoidAsync("location.reload");
}
