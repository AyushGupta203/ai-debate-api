using System.Net;
using System.Text.Json;

namespace AIDebate.Api.Middleware;

public class GlobalExceptionMiddleware
{
  private readonly RequestDelegate _next;
  private readonly ILogger<GlobalExceptionMiddleware> _logger;
   private readonly IWebHostEnvironment _env;

  public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger , IWebHostEnvironment env)
  {
    _next = next;
    _logger = logger;
    _env = env;

  }
  public async Task InvokeAsync(HttpContext context)
  {
    try
    {
      await _next(context);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex , "An unhandled exception occurred: {Message}", ex.Message);
      await HandleExceptionAsync(context, ex);

    }
  }

  private  async Task HandleExceptionAsync(HttpContext context, Exception exception)
  {
    context.Response.ContentType = "application/json";
    context.Response.StatusCode = (int)(HttpStatusCode.InternalServerError);

   

    var response = new
    {
      statusCode = context.Response.StatusCode,
      message = "An unexpected error occurred.",
      detailedMessage = _env.IsDevelopment()? exception.Message : "An unexpected error occurred."

    };

    var jsonResponse = JsonSerializer.Serialize(response);
    await context.Response.WriteAsync(jsonResponse);


  }
}