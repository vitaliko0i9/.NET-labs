using FoodDelivery.DAL.Data;
using FoodDelivery.DAL.Entities;
using Lab5.Dtos;
using Lab5.Errors;
using Lab5.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Lab5.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;

    public OrdersController(AppDbContext db)
    {
        _db = db;
    }

    // GET /api/orders?status=New&restaurantId=2&page=1
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<OrderListItemDto>>> GetAll([FromQuery] OrderQuery query, CancellationToken ct)
    {
        IQueryable<Order> orders = _db.Orders;

        if (query.Status is not null)
        {
            orders = orders.Where(o => o.Status == query.Status);
        }

        if (query.RestaurantId is not null)
        {
            orders = orders.Where(o => o.Items.Any(i => i.Dish.RestaurantId == query.RestaurantId));
        }

        orders = query.Desc
            ? orders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            : orders.OrderBy(o => o.CreatedAt).ThenBy(o => o.Id);

        return await orders
            .Select(o => new OrderListItemDto(
                o.Id, o.Customer.FullName,
                o.Items.Select(i => i.Dish.Restaurant.Name).FirstOrDefault(),
                o.CreatedAt, o.Status,
                o.Items.Sum(i => i.Quantity * i.UnitPrice)))
            .ToPagedResultAsync(query, ct);
    }

    // GET /api/orders/5
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> GetById(int id, CancellationToken ct)
    {
        return await LoadDetailsAsync(id, ct) ?? throw new NotFoundException("Замовлення", id);
    }

    // POST /api/orders
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsDto>> Create(CreateOrderDto dto, CancellationToken ct)
    {
        var customer = await _db.Customers.FindAsync([dto.CustomerId], ct)
            ?? throw new NotFoundException("Клієнт", dto.CustomerId);

        var order = new Order
        {
            CustomerId = customer.Id,
            // Граничний випадок: адресу не передано (null) → беремо з профілю клієнта
            DeliveryAddress = dto.DeliveryAddress ?? customer.DefaultAddress,
            CreatedAt = DateTime.UtcNow,
            Status = OrderStatus.New,
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = order.Id }, await LoadDetailsAsync(order.Id, ct));
    }

    // POST /api/orders/5/items
    [HttpPost("{id:int}/items")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderItemDto>> AddItem(int id, AddOrderItemDto dto, CancellationToken ct)
    {
        var order = await FindOrderAsync(id, ct);
        EnsureItemsEditable(order);

        var dish = await _db.Dishes.FindAsync([dto.DishId], ct)
            ?? throw new NotFoundException("Страва", dto.DishId);

        // Унікальний індекс (OrderId, DishId): без перевірки повторна страва дала б 500
        if (await _db.OrderItems.AnyAsync(i => i.OrderId == order.Id && i.DishId == dish.Id, ct))
        {
            throw new ConflictException($"Страва «{dish.Name}» уже є в замовленні, змініть її кількість");
        }

        // Ціна копіюється на момент додавання: пізніші зміни ціни страви позицію не змінюють
        var item = new OrderItem { OrderId = order.Id, DishId = dish.Id, Quantity = dto.Quantity, UnitPrice = dish.Price };
        _db.OrderItems.Add(item);
        await _db.SaveChangesAsync(ct);

        // Окремого GET для позиції немає, тому Location вказує на замовлення
        return CreatedAtAction(nameof(GetById), new { id = order.Id },
            new OrderItemDto(item.Id, dish.Id, dish.Name, item.Quantity, item.UnitPrice, item.Quantity * item.UnitPrice));
    }

    // PUT /api/orders/5/items/12
    [HttpPut("{id:int}/items/{lineId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateItem(int id, int lineId, UpdateOrderItemDto dto, CancellationToken ct)
    {
        var order = await FindOrderAsync(id, ct);
        EnsureItemsEditable(order);

        var item = await FindItemAsync(order.Id, lineId, ct);
        item.Quantity = dto.Quantity;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // DELETE /api/orders/5/items/12
    [HttpDelete("{id:int}/items/{lineId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RemoveItem(int id, int lineId, CancellationToken ct)
    {
        var order = await FindOrderAsync(id, ct);
        EnsureItemsEditable(order);

        var item = await FindItemAsync(order.Id, lineId, ct);
        _db.OrderItems.Remove(item);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // POST /api/orders/5/start-cooking — New → Cooking
    [HttpPost("{id:int}/start-cooking")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> StartCooking(int id, CancellationToken ct) =>
        ChangeStatusAsync(id, [OrderStatus.New], OrderStatus.Cooking, ct);

    // POST /api/orders/5/dispatch — Cooking → OnTheWay
    [HttpPost("{id:int}/dispatch")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Dispatch(int id, CancellationToken ct) =>
        ChangeStatusAsync(id, [OrderStatus.Cooking], OrderStatus.OnTheWay, ct);

    // POST /api/orders/5/deliver — OnTheWay → Delivered
    [HttpPost("{id:int}/deliver")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Deliver(int id, CancellationToken ct) =>
        ChangeStatusAsync(id, [OrderStatus.OnTheWay], OrderStatus.Delivered, ct);

    // POST /api/orders/5/cancel — New → Cancelled
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Cancel(int id, CancellationToken ct) =>
        ChangeStatusAsync(id, [OrderStatus.New], OrderStatus.Cancelled, ct);

    // ---- Допоміжні методи ----

    private async Task<OrderDetailsDto?> LoadDetailsAsync(int id, CancellationToken ct)
    {
        return await _db.Orders
            .Where(o => o.Id == id)
            .Select(o => new OrderDetailsDto(
                o.Id, o.CustomerId, o.Customer.FullName,
                o.Items.Select(i => i.Dish.Restaurant.Name).FirstOrDefault(),
                o.DeliveryAddress, o.CreatedAt, o.Status,
                o.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new OrderItemDto(i.Id, i.DishId, i.Dish.Name, i.Quantity, i.UnitPrice, i.Quantity * i.UnitPrice))
                    .ToList(),
                o.Items.Sum(i => i.Quantity * i.UnitPrice)))
            .FirstOrDefaultAsync(ct);
    }

    private async Task<Order> FindOrderAsync(int id, CancellationToken ct)
    {
        return await _db.Orders.FindAsync([id], ct)
            ?? throw new NotFoundException("Замовлення", id);
    }

    // Позиція шукається за парою (замовлення, позиція): позиція іншого замовлення дає 404
    private async Task<OrderItem> FindItemAsync(int orderId, int lineId, CancellationToken ct)
    {
        return await _db.OrderItems.FirstOrDefaultAsync(i => i.Id == lineId && i.OrderId == orderId, ct)
            ?? throw new NotFoundException("Позиція замовлення", lineId);
    }

    private static void EnsureItemsEditable(Order order)
    {
        if (order.Status != OrderStatus.New)
        {
            throw new ConflictException(
                $"Страви можна змінювати лише в замовленні зі статусом New, поточний статус — {order.Status}");
        }
    }

    private async Task<IActionResult> ChangeStatusAsync(
        int id, OrderStatus[] allowedFrom, OrderStatus to, CancellationToken ct)
    {
        var order = await FindOrderAsync(id, ct);
        if (!allowedFrom.Contains(order.Status))
        {
            throw new ConflictException($"Перехід {order.Status} → {to} недопустимий");
        }

        order.Status = to;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
