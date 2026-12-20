namespace Keto_Cta;

/// <summary>
/// One study participant built from the CSV header through the data dictionary.
/// Element and Visit stay in use; this record is the loader's subject and is
/// converted to an Element so the rest of the program sees the same objects.
/// </summary>
public sealed class Subject
{
    public Subject(string id, IReadOnlyList<Visit> visits)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(visits);
        Id = id;
        Visits = visits;
    }

    public string Id { get; }

    /// <summary>
    /// Visits in study order: index 0 is CSV prefix V1_ (Jill's visit 1, titles' visit 0).
    /// </summary>
    public IReadOnlyList<Visit> Visits { get; }

    public Element ToElement() => new(Id, Visits.ToList());
}
