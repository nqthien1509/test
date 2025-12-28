using BizFlow.OrderAPI.Data;
using BizFlow.OrderAPI.DTOs;
using BizFlow.OrderAPI.DbModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizFlow.OrderAPI.Controllers
{
    [ApiController]
[Route("api/customers")]
public class CustomersController : ControllerBase

    {
        private readonly OrderDbContext _context;

        public CustomersController(OrderDbContext context)
        {
            _context = context;
        }

        // ==============================
        // GET: api/customers/{id}/history
        // ==============================
        [HttpGet("{id}/history")]
        public async Task<IActionResult> GetHistory(Guid id)
        {
            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == id);

            if (customer == null)
                return NotFound("Khách hàng không tồn tại.");

            var totalDebt = await _context.DebtLogs
                .Where(d => d.CustomerId == id)
                .SumAsync(d => d.Amount);

            var orders = await _context.Orders
                .Where(o => o.CustomerId == id)
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new OrderHistoryItemDto
                {
                    Id = o.Id,
                    OrderCode = o.OrderCode,
                    TotalAmount = o.TotalAmount,
                    Status = o.Status,
                    OrderDate = o.OrderDate,
                    PaymentMethod = o.PaymentMethod
                })
                .ToListAsync();

            return Ok(new CustomerHistoryResponse
            {
                CustomerId = id,
                CurrentDebt = totalDebt,
                OrderCount = orders.Count,
                Orders = orders
            });
        }

        // =========================
        // POST: api/customers/pay-debt
        // =========================
        [HttpPost("pay-debt")]
        public async Task<IActionResult> PayDebt([FromBody] PayDebtRequest request)
        {
            if (request.Amount <= 0)
                return BadRequest("Số tiền trả phải lớn hơn 0.");

            // 1️⃣ Tìm khách theo CustomerId + StoreId (QUAN TRỌNG)
            var customer = await _context.Customers
                .FirstOrDefaultAsync(c =>
                    c.Id == request.CustomerId &&
                    c.StoreId == request.StoreId
                );

            if (customer == null)
                return NotFound("Khách hàng không tồn tại.");

            // 2️⃣ Không cho trả vượt nợ
            if (request.Amount > customer.CurrentDebt)
                return BadRequest("Số tiền trả vượt quá số nợ hiện tại.");

            // 3️⃣ Ghi log trả nợ
            _context.DebtLogs.Add(new DebtLog
            {
                CustomerId = request.CustomerId,
                StoreId = request.StoreId,
                Amount = -request.Amount,      // ÂM → trả nợ
                Action = "Repayment",
                Reason = "Khách thanh toán nợ",
                CreatedAt = DateTime.UtcNow
            });

            // 4️⃣ Cập nhật Customer
            customer.CurrentDebt -= request.Amount;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Thanh toán nợ thành công",
                RemainingDebt = customer.CurrentDebt
            });
        }
    }
}
