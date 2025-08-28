using Microsoft.AspNetCore.Mvc;
using ABCRetailers.Models;
using ABCRetailers.Services;
using System.Text.Json;
using ABCRetailers.Models.ViewModels;
using System;
using System.Threading.Tasks;

namespace ABCRetailers.Controllers
{
    public class OrderController : Controller
    {
        private readonly IAzureStorageService _storageService;

        public OrderController(IAzureStorageService storageService)
        {
            _storageService = storageService;
        }

        public async Task<IActionResult> Index()
        {
            var orders = await _storageService.GetAllEntitiesAsync<Order>();
            return View(orders);
        }

        public async Task<IActionResult> Create()
        {
            var model = new OrderCreateViewModel();
            await PopulateDropdowns(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OrderCreateViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var customer = await _storageService.GetEntityAsync<Customer>("Customer", model.CustomerId);
                    var product = await _storageService.GetEntityAsync<Product>("Product", model.ProductId);

                    if (customer == null || product == null)
                    {
                        await PopulateDropdowns(model);
                        ModelState.AddModelError("", "Customer or Product not found.");
                        return View(model);
                    }

                    var order = new Order
                    {
                        PartitionKey = "Order",
                        RowKey = Guid.NewGuid().ToString(),
                        CustomerId = model.CustomerId,
                        Username = customer.Username,
                        ProductId = model.ProductId,
                        ProductName = product.ProductName,
                        OrderDate = DateTime.UtcNow,
                        Quantity = model.Quantity,
                        UnitPrice = (double)product.Price,
                        TotalPrice = model.Quantity * (double)product.Price,
                        Status = "Submitted"
                    };

                    await _storageService.AddEntityAsync(order);

                    var queueMessage = new
                    {
                        OrderId = order.RowKey,
                        Username = order.Username,
                        OrderDate = order.OrderDate,
                        TotalPrice = order.TotalPrice
                    };
                    await _storageService.SendMessageAsync("order-notifications", JsonSerializer.Serialize(queueMessage));

                    TempData["Success"] = "Order created successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", $"Error creating order: {ex.Message}");
                    await PopulateDropdowns(model);
                }
            }
            await PopulateDropdowns(model);
            return View(model);
        }

        public async Task<IActionResult> Details(string partitionKey, string rowKey)
        {
            // Check for missing keys
            if (string.IsNullOrEmpty(partitionKey) || string.IsNullOrEmpty(rowKey))
            {
                TempData["Error"] = "The request is missing the order's unique keys.";
                return RedirectToAction(nameof(Index));
            }

            var order = await _storageService.GetEntityAsync<Order>(partitionKey, rowKey);

            if (order == null)
            {
                TempData["Error"] = $"Order not found with RowKey '{rowKey}'. It may have been deleted or the link is incorrect.";
                return RedirectToAction(nameof(Index));
            }

            return View(order);
        }

        public async Task<IActionResult> Edit(string partitionKey, string rowKey)
        {
            if (string.IsNullOrEmpty(partitionKey) || string.IsNullOrEmpty(rowKey))
                return NotFound();

            var order = await _storageService.GetEntityAsync<Order>(partitionKey, rowKey);

            if (order == null)
                return NotFound();

            return View(order);
        }

        // This is a new, simplified POST action for the view to target.
        [HttpPost]
        public async Task<IActionResult> UpdateOrder(string rowKey, string status)
        {
            try
            {
                var order = await _storageService.GetEntityAsync<Order>("Order", rowKey);
                if (order == null)
                {
                    return NotFound();
                }

                // Update only the status from the form
                order.Status = status;

                await _storageService.UpdateEntityAsync(order);

                TempData["Success"] = "Order updated successfully!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error updating order: {ex.Message}";
                return RedirectToAction(nameof(Edit), new { partitionKey = "Order", rowKey });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Delete(string partitionKey, string rowKey)
        {
            try
            {
                await _storageService.DeleteEntityAsync<Order>(partitionKey, rowKey);
                TempData["Success"] = "Order deleted successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error deleting order: {ex.Message}";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<JsonResult> UpdateOrderStatus(string partitionKey, string rowKey, string newStatus)
        {
            try
            {
                var order = await _storageService.GetEntityAsync<Order>(partitionKey, rowKey);
                if (order == null)
                    return Json(new { success = false, message = "Order not found" });

                var previousStatus = order.Status;
                order.Status = newStatus;
                await _storageService.UpdateEntityAsync(order);

                var statusMessage = new
                {
                    OrderId = order.RowKey,
                    CustomerId = order.CustomerId,
                    CustomerName = order.Username,
                    ProductName = order.ProductName,
                    PreviousStatus = previousStatus,
                    NewStatus = newStatus,
                    UpdatedDate = DateTime.UtcNow,
                    UpdatedBy = "System"
                };
                await _storageService.SendMessageAsync("order-notifications", JsonSerializer.Serialize(statusMessage));

                return Json(new { success = true, message = $"Order status updated to {newStatus}" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private async Task PopulateDropdowns(OrderCreateViewModel model)
        {
            model.Customers = await _storageService.GetAllEntitiesAsync<Customer>();
            model.Products = await _storageService.GetAllEntitiesAsync<Product>();
        }
    }
}
