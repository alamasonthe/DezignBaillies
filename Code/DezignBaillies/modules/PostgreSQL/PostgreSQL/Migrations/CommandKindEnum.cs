namespace PostgreSQL.Migrations;

internal enum CommandKindEnum
{
    Active,

    /// <summary>Written as a comment. It does nothing until the user removes the comment marks.</summary>
    Inactive,

    /// <summary>Something that the script does not do. Its SQL, if any, is only a proposal.</summary>
    Omission
}
