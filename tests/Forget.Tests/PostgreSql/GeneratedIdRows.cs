using Dapper;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;


namespace Forget.Tests.PostgreSql
{
    [Table("GeneratedInt", Schema = "dbo")]
    internal sealed class GeneratedIntRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedInt", Schema = "dbo")]
    internal sealed class GeneratedNullableRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int? Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedInt", Schema = "dbo")]
    internal sealed class GeneratedDecimalRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public decimal Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedInt", Schema = "dbo")]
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

    [Table("GeneratedInt", Schema = "dbo")]
    internal sealed class GeneratedInheritedRow : GeneratedRowBase
    {
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>A key whose column has another name, and whose property name cannot be an Oracle bind variable.</summary>
    [Table("GeneratedLong", Schema = "dbo")]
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

    [Table("GeneratedInt", Schema = "dbo")]
    internal sealed class GeneratedTokenRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public GeneratedToken Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedUuid", Schema = "dbo")]
    internal sealed class GeneratedUuidRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedByTrigger", Schema = "dbo")]
    internal sealed class GeneratedByTriggerRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedSkipped", Schema = "dbo")]
    internal sealed class GeneratedSkippedRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedTypes", Schema = "dbo")]
    internal sealed class GeneratedTypesRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public int? Number { get; set; }
        public decimal? Price { get; set; }
        public DateTime? Moment { get; set; }
        public bool? Flag { get; set; }
        public byte[]? Data { get; set; }
        public string? Note { get; set; }
    }

    [Table("GeneratedUnchanged", Schema = "dbo")]
    internal sealed class GeneratedUnchangedRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedConcurrent", Schema = "dbo")]
    internal sealed class GeneratedConcurrentRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
