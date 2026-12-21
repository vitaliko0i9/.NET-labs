using System.ComponentModel.DataAnnotations;
using FoodDelivery.DAL.Entities;

namespace Lab5.Dtos;

public record OrderListItemDto(
    int Id, string CustomerName, string? RestaurantName, DateTime CreatedAt,
    OrderStatus Status, decimal Total);

public record OrderItemDto(int Id, int DishId, string DishName, int Quantity, decimal UnitPrice, decimal LineTotal);

public record OrderDetailsDto(
    int Id, int CustomerId, string CustomerName, string? RestaurantName, string DeliveryAddress,
    DateTime CreatedAt, OrderStatus Status, List<OrderItemDto> Items, decimal Total);

public class OrderQuery : PageQuery
{
    public OrderStatus? Status { get; set; }
    public int? RestaurantId { get; set; }
    public bool Desc { get; set; } = true;  
}

public record CreateOrderDto(
    [Range(1, int.MaxValue)] int CustomerId,
    [StringLength(200, MinimumLength = 5, ErrorMessage = "Адреса доставки має містити від 5 до 200 символів")]
    string? DeliveryAddress);

public record AddOrderItemDto(
    [Range(1, int.MaxValue)] int DishId,
    [Range(1, 20)] int Quantity);

public record UpdateOrderItemDto(
    [Range(1, 20)] int Quantity);
