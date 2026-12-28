using Dapper;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;


namespace Forget.Tests.MySql
{
    [Table("GeneratedInt")]
    internal sealed class GeneratedIntRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedInt")]
    internal sealed class GeneratedNullableRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int? Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedInt")]
    internal sealed class GeneratedDecimalRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public decimal Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedInt")]
    internal sealed class GeneratedReadOnlyRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; }

        public string Name { get; set; } = string.Empty;
    }

    internal abstract class GeneratedRowBase
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; private set; }
    }

    [Table("GeneratedInt")]
    internal sealed class GeneratedInheritedRow : GeneratedRowBase
    {
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>A key whose column has another name, and whose property name cannot be an Oracle bind variable.</summary>
    [Table("GeneratedLong")]
    internal sealed class GeneratedLongRow
    {
        [Key]
        [Column("Number")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long Uid { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    internal readonly record struct GeneratedToken(int Value);

    internal sealed class GeneratedTokenHandler : SqlMapper.TypeHandler<GeneratedToken>
    {
        public override void SetValue(IDbDataParameter parameter, GeneratedToken value)
        {
            parameter.DbType = DbType.Int32;
            parameter.Value = value.Value;
        }

        public override GeneratedToken Parse(object value)
        {
            return new GeneratedToken(Convert.ToInt32(value));
        }
    }

    [Table("GeneratedInt")]
    internal sealed class GeneratedTokenRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public GeneratedToken Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedUuid")]
    internal sealed class GeneratedUuidRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedUuidShort")]
    internal sealed class GeneratedUuidShortRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public ulong Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
