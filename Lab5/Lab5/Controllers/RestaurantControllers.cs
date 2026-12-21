using FoodDelivery.DAL.Entities;
using FoodDelivery.DAL.Data;
using Lab5.Dtos;
using Lab5.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lab5.Controllers;


[ApiController]
[Route("api/restaurants")]
public class RestaurantController : ControllerBase
{
    private readonly AppDbContext _db;
    public RestaurantController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<RestaurantDto>>> GetAll(CancellationToken ct)
    {
        return await _db.Restaurants
            .OrderBy(a => a.Name)
            .Select(a => a.ToDto())
            .ToListAsync(ct);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RestaurantDto>> GetById(int id, CancellationToken ct)
    {
        var restaurant = await _db.Restaurants.FindAsync([id], ct)
            ?? throw new NotFoundException("Ресторан", id);
        return restaurant.ToDto();
    }

    [HttpGet("{id:int}/dishes")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<DishDto>>> GetDishes(int id, CancellationToken ct)
    {
        if (!await _db.Restaurants.AnyAsync(args => args.Id == id, ct))
        {
            throw new NotFoundException("Ресторан", id);
        }

        return await _db.Dishes
            .Where(b => b.RestaurantId == id)
            .OrderBy(b => b.Price)
            .Select(b => b.ToDto())
            .ToListAsync(ct);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RestaurantDto>> Create(SaveRestaurantDto dto, CancellationToken ct)
    {
        if (await _db.Restaurants.AnyAsync(r => r.Name == dto.Name, ct))
        {
            throw new ConflictException($"Ресторан «{dto.Name}» уже існує");
        }

        var restaurant = new Restaurant { Name = dto.Name, Address = dto.Address, MinOrderAmount = dto.MinOrderAmount, IsOpen = dto.IsOpen };
        _db.Restaurants.Add(restaurant);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = restaurant.Id }, restaurant.ToDto());
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, SaveRestaurantDto dto, CancellationToken ct)
    {
        var restaurant = await _db.Restaurants.FindAsync([id], ct)
            ?? throw new NotFoundException("Ресторан", id);

        if (await _db.Restaurants.AnyAsync(r => r.Name == dto.Name && r.Id != id, ct))
        {
            throw new ConflictException($"Ресторан «{dto.Name}» уже існує");
        }

        restaurant.Name = dto.Name;
        restaurant.Address = dto.Address;
        restaurant.MinOrderAmount = dto.MinOrderAmount;
        restaurant.IsOpen = dto.IsOpen;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var restaurant = await _db.Restaurants.FindAsync([id], ct)
            ?? throw new NotFoundException("Ресторан", id);

        // Зовнішній ключ Dish → Restaurant має Restrict: без перевірки була б 500
        if (await _db.Dishes.AnyAsync(d => d.RestaurantId == id, ct))
        {
            throw new ConflictException("Не можна видалити ресторан, у якого є страви");
        }

        _db.Restaurants.Remove(restaurant);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
