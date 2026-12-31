namespace Honeyslop.Data.Enums;

// Who made the response of an entry, recorded with the response.
public enum EntryOrigin
{
    // No response yet, or one stored before this was recorded.
    Unknown = 0,

    Written = 1,

    // By the model, with a comment of a person.
    Guided = 2,

    Generated = 3,

    // By the worker, which knows the response without the model.
    Fixed = 4,
}
