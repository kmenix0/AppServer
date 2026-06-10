using AppServer.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;

namespace AppServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IDistributedCache _cache;
        private const string CacheKeyPrefix = "Product_";

        public ProductsController(AppDbContext context, IDistributedCache cache)
        {
            _context = context;
            _cache = cache;
        }


        [HttpGet("{id}")]
        public async Task<IActionResult> GetProduct(int id)
        {
            var cacheKey = $"{CacheKeyPrefix}{id}";

            var cachedProduct = await _cache.GetStringAsync(cacheKey);
            if (!string.IsNullOrEmpty(cachedProduct))
            {
                var product = JsonSerializer.Deserialize<Product>(cachedProduct);
                return Ok(product);
            }

            var productFromDb = await _context.Products.FindAsync(id);
            if (productFromDb == null)
            {
                return NotFound(new { Message = $"Produkt o ID {id} nie został znaleziony." });
            }

            var cacheOptions = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
            };
            await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(productFromDb), cacheOptions);

            return Ok(productFromDb);
        }

        [HttpPost]
        public async Task<IActionResult> CreateProduct([FromBody] Product product)
        {
            if (product == null || string.IsNullOrWhiteSpace(product.Name))
            {
                return BadRequest("Nieprawidłowe dane produktu.");
            }

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            var cacheKey = $"{CacheKeyPrefix}{product.Id}";
            var cacheOptions = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) };
            await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(product), cacheOptions);

            return CreatedAtAction(nameof(GetProduct), new { id = product.Id }, product);
        }
    }
}