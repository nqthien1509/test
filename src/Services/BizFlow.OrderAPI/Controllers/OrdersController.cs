using BizFlow.OrderAPI.Data;
using BizFlow.OrderAPI.DbModels;
using BizFlow.OrderAPI.DTOs;
using BizFlow.OrderAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizFlow.OrderAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OrdersController : ControllerBase
    {
        private readonly OrderDbContext _context;
        private readonly ProductServiceClient _productService;

        public OrdersController(
            OrderDbContext context,
            ProductServiceClient productService)
        {
            _context = context;
            _productService = productService;
        }

        // =========================
        // POST: api/orders
        // =========================
        [HttpPost]
        public async Task<IActionResult> CreateOrder(
            [FromBody] CreateOrderRequest request)
        {
            if (request.Items == null || !request.Items.Any())
                return BadRequest("Đơn hàng rỗng.");

            // =========================
            // 0️⃣ KIỂM TRA KHÁCH HÀNG
            // =========================
            var customer = await _context.Customers
                .FirstOrDefaultAsync(c =>
                    c.Id == request.CustomerId &&
                    c.StoreId == request.StoreId
                );

            if (customer == null)
                return BadRequest("Khách hàng không tồn tại trong cửa hàng.");

            // =========================
            // 1️⃣ CHECK KHO + LẤY GIÁ
            // =========================
            var checkStockRequest = request.Items.Select(i =>
                new CheckStockRequest
                {
                    ProductId = i.ProductId,
                    UnitId = i.UnitId,
                    Quantity = i.Quantity
                }).ToList();

            var stockResults =
                await _productService.CheckStockAsync(checkStockRequest);

            var notEnough =
                stockResults.FirstOrDefault(x => !x.IsEnough);

            if (notEnough != null)
                return BadRequest(
                    $"Sản phẩm ID {notEnough.ProductId} không đủ hàng.");

            // =========================
            // 2️⃣ TẠO ĐƠN
            // =========================
            var order = new Order
            {
                OrderCode = $"ORD-{DateTime.Now:yyyyMMddHHmmss}",
                CustomerId = request.CustomerId,
                StoreId = request.StoreId,
                OrderDate = DateTime.UtcNow,
                PaymentMethod = request.PaymentMethod,
                Status = "Pending",
                OrderItems = new List<OrderItem>()
            };

            decimal totalAmount = 0;

            foreach (var item in request.Items)
            {
                var stock = stockResults.First(x =>
                    x.ProductId == item.ProductId);

                var orderItem = new OrderItem
                {
                    ProductId = item.ProductId,
                    UnitId = item.UnitId,
                    Quantity = item.Quantity,
                    UnitPrice = stock.UnitPrice,
                    Total = stock.UnitPrice * item.Quantity
                };

                order.OrderItems.Add(orderItem);
                totalAmount += orderItem.Total;
            }

            order.TotalAmount = totalAmount;

            // =========================
            // 3️⃣ GHI NỢ & CHẶN HẠN MỨC
            // =========================
            if (request.PaymentMethod == "Debt")
            {
                // A. Tính tổng nợ hiện tại (theo Customer + Store)
                var currentDebt = await _context.DebtLogs
                    .Where(d =>
                        d.CustomerId == request.CustomerId &&
                        d.StoreId == request.StoreId
                    )
                    .SumAsync(d => d.Amount);

                // B. Hạn mức tín dụng
                decimal creditLimit = 50_000_000;

                // C. Kiểm tra vượt hạn mức
                if (currentDebt + totalAmount > creditLimit)
                {
                    return BadRequest(
                        $"Khách đang nợ {currentDebt:N0}đ. " +
                        $"Đơn này {totalAmount:N0}đ sẽ vượt hạn mức {creditLimit:N0}đ.");
                }

                // D. Ghi log tăng nợ
                _context.DebtLogs.Add(new DebtLog
                {
                    CustomerId = request.CustomerId,
                    StoreId = request.StoreId,
                    Amount = totalAmount,          // + → tăng nợ
                    Action = "Debit",
                    Reason = $"Nợ đơn hàng {order.OrderCode}",
                    CreatedAt = DateTime.UtcNow
                });

                // E. Đồng bộ Customer
                customer.CurrentDebt += totalAmount;
            }

            // =========================
            // 4️⃣ LƯU ĐƠN
            // =========================
            order.Status = "Confirmed";
            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            // =========================
            // 5️⃣ TRỪ KHO
            // =========================
            foreach (var item in order.OrderItems)
            {
                await _productService.DeductStockAsync(
                    item.ProductId,
                    item.UnitId,
                    item.Quantity);
            }

            return Ok(new
            {
                Message = "Tạo đơn thành công",
                OrderId = order.Id,
                TotalAmount = order.TotalAmount
            });
        }
    }
}
