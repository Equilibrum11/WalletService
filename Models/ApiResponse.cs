namespace WalletService.Models;

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ErrorDetails { get; set; }
    public int StatusCode { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    public static ApiResponse<T> Ok(T data, int statusCode = 200)
    {
        return new ApiResponse<T>
        {
            Success = true,
            Data = data,
            StatusCode = statusCode
        };
    }

    public static ApiResponse<T> Error(string message, int statusCode = 500, string? details = null)
    {
        return new ApiResponse<T>
        {
            Success = false,
            ErrorMessage = message,
            ErrorDetails = details,
            StatusCode = statusCode
        };
    }
}

public class ApiResponse : ApiResponse<object>
{
    public static ApiResponse Ok(int statusCode = 200)
    {
        return new ApiResponse
        {
            Success = true,
            StatusCode = statusCode
        };
    }

    public static new ApiResponse Error(string message, int statusCode = 500, string? details = null)
    {
        return new ApiResponse
        {
            Success = false,
            ErrorMessage = message,
            ErrorDetails = details,
            StatusCode = statusCode
        };
    }
}