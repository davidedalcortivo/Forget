namespace Forget.Core.Models
{
    internal sealed class DbColumnInfo
    {
        public required string Name { get; init; }
        public string? DataType { get; init; }
        public bool? IsScalar { get; init; }
    }
}
