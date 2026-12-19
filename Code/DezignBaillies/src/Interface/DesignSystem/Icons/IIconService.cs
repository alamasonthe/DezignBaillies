namespace DesignSystem.Icons;

public interface IIconService
{
    VectorIcon GetIcon(string name);
    VectorIcon? FindIcon(string? name);
}
