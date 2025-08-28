using Microsoft.AspNetCore.Mvc;
using ABCRetailers.Models;
using ABCRetailers.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using System;

namespace ABCRetailers.Controllers
{
    public class ProductController : Controller
    {
        // Dependency injection for the storage service and logger
        private readonly IAzureStorageService _storageService;
        private readonly ILogger<ProductController> _logger;

        public ProductController(IAzureStorageService storageService, ILogger<ProductController> logger)
        {
            _storageService = storageService;
            _logger = logger;
        }

        // Action to display all products in a list
        public async Task<IActionResult> Index()
        {
            var products = await _storageService.GetAllEntitiesAsync<Product>();
            return View(products);
        }

        // GET action for creating a new product
        public IActionResult Create()
        {
            return View();
        }

        // POST action for creating a new product
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Product product, IFormFile imageFile)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    if (imageFile != null && imageFile.Length > 0)
                    {
                        var imageUrl = await _storageService.UploadImageAsync(imageFile, "product-images");
                        product.ImageUrl = imageUrl;
                    }

                    await _storageService.AddEntityAsync(product);
                    TempData["Success"] = "Product created successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating product: {Message}", ex.Message);
                    ModelState.AddModelError("", $"Error creating product: {ex.Message}");
                }
            }
            return View(product);
        }

        // GET action to display the edit form for a product
        public async Task<IActionResult> Edit(string partitionKey, string rowKey)
        {
            if (string.IsNullOrEmpty(partitionKey) || string.IsNullOrEmpty(rowKey))
            {
                return NotFound();
            }

            var product = await _storageService.GetEntityAsync<Product>(partitionKey, rowKey);

            if (product == null)
            {
                return NotFound();
            }
            return View(product);
        }

        // POST action to process the edit form and update the product
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Product product, IFormFile imageFile)
        {
            // Add a temporary logging line to check the incoming data
            _logger.LogInformation($"Attempting to edit product with PartitionKey: {product.PartitionKey}, RowKey: {product.RowKey}");

            if (!ModelState.IsValid)
            {
                // Return to the view with the product data to show validation errors
                return View(product);
            }

            try
            {
                // Fetch the original product from the database to get the latest ETag.
                var originalProduct = await _storageService.GetEntityAsync<Product>(product.PartitionKey, product.RowKey);

                // If the product no longer exists, return NotFound.
                if (originalProduct == null)
                {
                    // Log a warning with the exact keys that were not found
                    _logger.LogWarning($"Product with PartitionKey: {product.PartitionKey} and RowKey: {product.RowKey} was not found during edit.");
                    return NotFound();
                }

                // Update only the mutable properties from the form onto the original entity.
                originalProduct.ProductName = product.ProductName;
                originalProduct.Description = product.Description;
                originalProduct.Price = product.Price;
                originalProduct.StockAvailable = product.StockAvailable;

                // Handle optional image upload.
                if (imageFile != null && imageFile.Length > 0)
                {
                    // Upload new image and update the URL on the original product object.
                    var imageUrl = await _storageService.UploadImageAsync(imageFile, "product-images");
                    originalProduct.ImageUrl = imageUrl;
                }

                // Now update the entity using the original object, which has the correct ETag.
                await _storageService.UpdateEntityAsync(originalProduct);

                // Set success message and redirect to the index page.
                TempData["Success"] = "Product updated successfully!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                // Log the error and add a model error to display to the user.
                _logger.LogError(ex, "Error updating product: {Message}", ex.Message);
                ModelState.AddModelError("", $"Error updating product: {ex.Message}");

                // If an error occurs, return to the view with the product data so the user can see the error.
                return View(product);
            }
        }

        // POST action for deleting a product
        [HttpPost]
        public async Task<IActionResult> Delete(string partitionKey, string rowKey)
        {
            try
            {
                await _storageService.DeleteEntityAsync<Product>(partitionKey, rowKey);
                TempData["Success"] = "Product deleted successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error deleting product: {ex.Message}";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
