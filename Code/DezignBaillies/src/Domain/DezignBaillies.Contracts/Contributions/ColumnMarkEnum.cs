namespace DezignBaillies.Contracts.Contributions;

/// <summary>What the user says about a column with a mark in the diagram.</summary>
public enum ColumnMarkEnum
{
    /// <summary>The column is a favorite in all the diagrams of its database.</summary>
    Favorite,

    /// <summary>The column is a favorite of the perspective shown or edited at this moment.</summary>
    PerspectiveFavorite
}
