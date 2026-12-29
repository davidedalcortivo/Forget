using Forget.Tests.Core;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Tests.Sqlite
{
    /// <summary>
    /// The shape of a reference table keyed by an enum. <c>GetByIdRange</c>/<c>DeleteRange</c> receive the ids as
    /// the entity has them, and Dapper sends each one as the number under the enum.
    /// </summary>
    [Table("EnumIdRow")]
    internal sealed class EnumIdRow
    {
        public TypeMatrixKind Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>The same id-range paths with a <see cref="Guid"/> key, the most common non-integer key.</summary>
    [Table("GuidIdRow")]
    internal sealed class GuidIdRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// A table keyed by a string. SQLite compares strings exactly, so <c>'abc'</c> and <c>'ABC'</c> are two keys
    /// to the database as well as to .NET.
    /// </summary>
    [Table("StringIdRow")]
    internal sealed class StringIdRow
    {
        [Key]
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>A table keyed by a <c>byte[]</c>, whose .NET equality is by reference and not by content.</summary>
    [Table("BinaryIdRow")]
    internal sealed class BinaryIdRow
    {
        public byte[] Id { get; set; } = [];
        public string Name { get; set; } = string.Empty;
    }
}