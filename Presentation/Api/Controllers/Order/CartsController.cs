using System;
using System.Linq;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Order;
using Application.Services;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Business
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CartsController : ControllerBase
    {
        private readonly ICartService _cartService;
        private readonly ICartItemService _cartItemService;

        public CartsController(ICartService cartService, ICartItemService cartItemService)
        {
            _cartService = cartService;
            _cartItemService = cartItemService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await _cartService.GetAllAsync();
            var result = items.Select(MapToDto).ToList();
            return Ok(ApiResponse<List<CartDto>>.Success(result));
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var item = await _cartService.GetByIdAsync(id);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Bulunamadı", 404));

            return Ok(ApiResponse<CartDto>.Success(MapToDto(item)));
        }

        [HttpGet("user/{userId:guid}")]
        public async Task<IActionResult> GetByUserId(Guid userId)
        {
            var item = await _cartService.GetByUserIdAsync(userId);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Sepet bulunamadı", 404));

            return Ok(ApiResponse<CartDto>.Success(MapToDto(item)));
        }

        [HttpGet("customer/{customerId:guid}")]
        public async Task<IActionResult> GetByCustomerId(Guid customerId)
        {
            var item = await _cartService.GetByCustomerIdAsync(customerId);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Sepet bulunamadı", 404));

            return Ok(ApiResponse<CartDto>.Success(MapToDto(item)));
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateCartRequest request)
        {
            var entity = new Cart
            {
                UserId = request.UserId,
                CustomerId = request.CustomerId,
                CurrencyCode = request.CurrencyCode
            };
            var created = await _cartService.CreateAsync(entity);
            return Ok(ApiResponse<CartDto>.Created(MapToDto(created)));
        }

        [HttpPost("{cartId:guid}/items")]
        public async Task<IActionResult> AddItem(Guid cartId, [FromBody] AddCartItemRequest request)
        {
            var cart = await _cartService.GetByIdAsync(cartId);
            if (cart == null)
                return NotFound(ApiResponse<object>.Fail("Sepet bulunamadı", 404));

            var entity = new CartItem
            {
                CartId = cartId,
                ProductId = request.ProductId,
                Quantity = request.Quantity,
                UnitPrice = request.UnitPrice
            };
            await _cartItemService.CreateAsync(entity);

            var updatedCart = await _cartService.GetByIdAsync(cartId);
            return Ok(ApiResponse<CartDto>.Success(MapToDto(updatedCart!)));
        }

        [HttpPost("{cartId:guid}/items/update/{itemId:guid}")]
        public async Task<IActionResult> UpdateItem(Guid cartId, Guid itemId, [FromBody] UpdateCartItemRequest request)
        {
            var item = await _cartItemService.GetByIdAsync(itemId);
            if (item == null || item.CartId != cartId)
                return NotFound(ApiResponse<object>.Fail("Ürün bulunamadı", 404));

            item.Quantity = request.Quantity;
            await _cartItemService.UpdateAsync(item);

            var updatedCart = await _cartService.GetByIdAsync(cartId);
            return Ok(ApiResponse<CartDto>.Success(MapToDto(updatedCart!)));
        }

        [HttpPost("{cartId:guid}/items/delete/{itemId:guid}")]
        public async Task<IActionResult> RemoveItem(Guid cartId, Guid itemId)
        {
            var item = await _cartItemService.GetByIdAsync(itemId);
            if (item == null || item.CartId != cartId)
                return NotFound(ApiResponse<object>.Fail("Ürün bulunamadı", 404));

            await _cartItemService.DeleteAsync(itemId);

            var updatedCart = await _cartService.GetByIdAsync(cartId);
            return Ok(ApiResponse<CartDto>.Success(MapToDto(updatedCart!)));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _cartItemService.DeleteByCartIdAsync(id);
            await _cartService.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Sepet başarıyla silindi."));
        }

        [HttpPost("{cartId:guid}/clear")]
        public async Task<IActionResult> ClearCart(Guid cartId)
        {
            await _cartItemService.DeleteByCartIdAsync(cartId);
            return Ok(ApiResponse<object>.NoContent("Sepet temizlendi."));
        }

        private static CartDto MapToDto(Cart cart)
        {
            var items = cart.CartItems?.Select(ci => new CartItemDto(
                ci.Id,
                ci.ProductId,
                ci.Product?.Name,
                ci.Product?.ImageUrl,
                ci.Quantity,
                ci.UnitPrice,
                ci.TotalPrice
            )).ToList() ?? [];

            return new CartDto(
                cart.Id,
                cart.UserId,
                cart.CustomerId,
                cart.CurrencyCode,
                items,
                items.Sum(i => i.TotalPrice)
            );
        }
    }
}
