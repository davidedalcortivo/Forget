using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Tests.Oracle
{
    /// <summary>
    /// Ordinary names that Oracle refuses for a parameter: most of them are reserved words, and a parameter can't begin
    /// with an underscore.
    /// </summary>
    [Table("ReservedNameRow", Schema = "dbo")]
    internal sealed class ReservedNameRow
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Number { get; set; }

        public DateTime Date { get; set; }
        public string? Comment { get; set; }
        public int? Size { get; set; }

#pragma warning disable IDE1006
        public string? _Code { get; set; }
#pragma warning restore IDE1006
    }

    [Table("ReservedGenerated", Schema = "dbo")]
    internal sealed class ReservedGenerated
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Forget.Core.Models.UpsertKey]
        public string? Level { get; set; }

        public DateTime Date { get; set; }
    }
}
