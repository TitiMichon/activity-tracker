namespace ActivityTracker.Core.Models;

/// <summary>
/// Why a restore point was made. Since #128 the history only makes <see cref="Change"/> points; the other kinds are
/// read from points made by older versions, until new changes replace them.
/// </summary>
public enum RestorePointKind
{
    /// <summary>Automatic: the data as it was before the first change of a day ("restore yesterday").</summary>
    Daily,

    /// <summary>A checkpoint made by the user, optionally named.</summary>
    Manual,

    /// <summary>Automatic: the data replaced by a restore, so the restore can be undone.</summary>
    BeforeRestore,

    /// <summary>Automatic: the data replaced by an imported backup.</summary>
    BeforeImport,

    /// <summary>Automatic: the data removed by "Delete all data".</summary>
    BeforeClear,

    /// <summary>Automatic: the data as it was before one change, described in <see cref="RestorePoint.Label"/> (#128).</summary>
    Change,
}

/// <summary>
/// A saved copy of the whole data at one moment (#44): since #128, before each of the last changes, restored by importing it like a backup. Only the description is
/// listed here; the data itself is kept apart (compressed, one storage key per point, on this device only).
/// A future sync between devices can add a log of operations between restore points: points have stable ids and a
/// content hash, and restoring goes through the same import as a backup.
/// </summary>
public sealed class RestorePoint
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTime CreatedAt { get; set; }

    public RestorePointKind Kind { get; set; }

    /// <summary>What the change was ("Mood logged"), or the name given to a checkpoint of an older version.</summary>
    public string? Label { get; set; }

    public int Activities { get; set; }

    public int Entries { get; set; }

    public int Tasks { get; set; }

    /// <summary>Hash of the data, so an unchanged state is not saved twice.</summary>
    public string Hash { get; set; } = "";

    /// <summary>Size of the stored (compressed) data in characters, to keep the history within its budget.</summary>
    public int Size { get; set; }
}
