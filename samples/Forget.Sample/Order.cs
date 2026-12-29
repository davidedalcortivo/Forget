using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace Forget.Sample
{
    [Table("Orders")]
    public class Order
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Customer { get; set; } = string.Empty;

        [NotMapped]
        public List<OrderLine> Lines { get; set; } = [];
    }
}
