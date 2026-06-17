namespace GoPos.Data;

public abstract class IAppStorageORM
{
    public abstract string TableName();

    /// <summary>
    /// Creates the table in the database if it does not already exist.
    /// Intended to be called once during database initialisation.
    /// </summary>
    public abstract void Init();

    /// <summary>
    /// Returns column definitions as { columnName → SQLite type + constraints }.
    /// Foreign-key constraint entries are allowed and must be added last.
    /// </summary>
    public abstract Dictionary<string, string> Fields();

    public abstract void SaveSettings();

    /// <summary>
    /// Queries the database and populates the instance's properties with the stored values.
    /// </summary>
    public abstract void LoadSettings();
}