using Microsoft.AspNetCore.Mvc;
using WalletService.Models;

namespace WalletService.Controllers;

public abstract class BaseController : ControllerBase
{
    protected IActionResult Ok<T>(T data)
    {
        var response = ApiResponse<T>.Ok(data);
        return base.Ok(response);
    }

    protected IActionResult Created<T>(T data)
    {
        var response = ApiResponse<T>.Ok(data, 201);
        return StatusCode(201, response);
    }

    protected new IActionResult NoContent()
    {
        var response = ApiResponse.Ok(204);
        return StatusCode(204, response);
    }

    protected IActionResult BadRequest(string message)
    {
        var response = ApiResponse.Error(message, 400);
        return StatusCode(400, response);
    }

    protected IActionResult NotFound(string message)
    {
        var response = ApiResponse.Error(message, 404);
        return StatusCode(404, response);
    }

    protected IActionResult Conflict(string message)
    {
        var response = ApiResponse.Error(message, 409);
        return StatusCode(409, response);
    }
}