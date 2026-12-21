using FoodDelivery.DAL.Data;
using FoodDelivery.DAL.Entities;
using Microsoft.AspNetCore.Mvc;
using Lab5.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Lab5.Controllers;



[ApiController]
[Route("api/dishes")]
public class DishesController : ControllerBase
{
    private readonly AppDbContext _db;
    public DishesController(AppDbContext db)
    {
        _db = db; 
    }

    [HttpGet]
    public async Task<ActionResult<List<DishDto>>> GetAll(CancellationToken ct)
    {
        return await _db.Dishes
            .OrderBy(d => d.RestaurantId)
            .ThenBy(d => d.Name)
            .Select(d => d.ToDto())
            .ToListAsync(ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DishDto>> GetById(int id, CancellationToken ct)
    {
        var dish = await _db.Dishes.FindAsync([id], ct);
        return dish is null ? NotFound() : dish.ToDto();
    }

    [HttpPost]
    public async Task<ActionResult<DishDto>> Create(SaveDishDto dto, CancellationToken ct)
    {
        if (await _db.Dishes.AnyAsync(d => d.RestaurantId == dto.RestaurantId && d.Name == dto.Name, ct))
        { 
            return Conflict($"In restaurant {dto.RestaurantId} already exist {dto.Name}");
        }

        var dish = new Dish
        {
            RestaurantId = dto.RestaurantId,
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            WeightGrams = dto.WeightGrams,
            IsAvailable = dto.IsAvailable
        };

        _db.Dishes.Add(dish);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = dish.Id }, dish.ToDto());
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SaveDishDto dto, CancellationToken ct)
    {
        var dish = await _db.Dishes.FindAsync([id], ct);
        if (dish is null)
        {
            return NotFound();
        }

        if (await _db.Dishes.AnyAsync(d => d.RestaurantId == dto.RestaurantId && d.Name == dto.Name && d.Id != id, ct))
        {
            return Conflict($"In restaurant {dto.RestaurantId} already exist dish «{dto.Name}».");
        }

        dish.RestaurantId = dto.RestaurantId;
        dish.Name = dto.Name;
        dish.Description = dto.Description;
        dish.Price = dto.Price;
        dish.WeightGrams = dto.WeightGrams;
        dish.IsAvailable = dto.IsAvailable;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }


    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var dish = await _db.Dishes.FindAsync([id], ct);
        if (dish is null)
        {
            return NotFound();
        }

        _db.Dishes.Remove(dish);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
