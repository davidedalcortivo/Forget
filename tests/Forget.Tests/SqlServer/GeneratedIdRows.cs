using Dapper;
using Forget.Core.Models;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;


namespace Forget.Tests.SqlServer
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

    [Table("GeneratedGuid", Schema = "dbo")]
    internal sealed class GeneratedGuidRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedText", Schema = "dbo")]
    internal sealed class GeneratedTextRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public string Id { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedSequence", Schema = "dbo")]
    internal sealed class GeneratedSequenceRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedAudited", Schema = "dbo")]
    internal sealed class GeneratedAuditedRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedInstead", Schema = "dbo")]
    internal sealed class GeneratedInsteadRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    /// <summary>An identity that decreases, in a table that stores its rows by name.</summary>
    [Table("GeneratedDescending", Schema = "dbo")]
    internal sealed class GeneratedDescendingRow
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

    [Table("GeneratedGuidAudited", Schema = "dbo")]
    internal sealed class GeneratedGuidAuditedRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [Table("GeneratedSequence", Schema = "dbo")]
    internal sealed class GeneratedSequenceByNameRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [UpsertKey]
        public string Name { get; set; } = string.Empty;

        public int Stock { get; set; }
    }

    [Table("GeneratedConcurrent", Schema = "dbo")]
    internal sealed class GeneratedConcurrentRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    /// <summary>The database generates the key of the row and the one <c>Upsert</c> looks it up by.</summary>
    [Table("GeneratedPublicId", Schema = "dbo")]
    internal sealed class GeneratedPublicIdRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [UpsertKey]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public Guid PublicId { get; set; }

        public string Name { get; set; } = string.Empty;
        public int Stock { get; set; }
    }

    /// <summary>A key that is not a number, with a natural key.</summary>
    [Table("GeneratedPublicId", Schema = "dbo")]
    internal sealed class GeneratedPublicKeyRow
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public Guid PublicId { get; set; }

        [UpsertKey]
        public string Name { get; set; } = string.Empty;

        public int Stock { get; set; }
    }

    /// <summary>An upsert key on a column that is not unique.</summary>
    [Table("GeneratedTypes", Schema = "dbo")]
    internal sealed class GeneratedByNoteRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [UpsertKey]
        public string? Note { get; set; }

        public int? Number { get; set; }
    }

    /// <summary>An upsert key on a column that keeps fewer decimals than the values it is given.</summary>
    [Table("GeneratedTypes", Schema = "dbo")]
    internal sealed class GeneratedByPriceRow
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [UpsertKey]
        public decimal Price { get; set; }

        public string? Note { get; set; }
    }
}
