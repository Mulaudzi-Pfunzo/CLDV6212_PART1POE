using System.ComponentModel.DataAnnotations;

namespace ABCRetailers.Models.ViewModels
{
    public class OrderCreateViewModel
    {
        // Existing properties
        [Required]
        [Display(Name = "Customer")]
        public string CustomerId { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Product")]
        public string ProductId { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Quantity")]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1")]
        public int Quantity { get; set; }

        [Required]
        [Display(Name = "Order Date")]
        [DataType(DataType.Date)]
        public DateTime OrderDate { get; set; } = DateTime.Today;

        [Required]
        [Display(Name = "Status")]
        public string Status { get; set; } = "Submitted";

        // Dropdowns
        public List<Customer> Customers { get; set; } = new();
        public List<Product> Products { get; set; } = new();

        // 🔹 Added fields required by OrderController
        public string CustomerPartitionKey { get; set; } = "Customer";
        public string CustomerRowKey { get; set; } = string.Empty;
        public string ProductPartitionKey { get; set; } = "Product";
        public string ProductRowKey { get; set; } = string.Empty;
    }
}
