using WeatherAggregator.Services;
using Asp.Versioning;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;
using WeatherAggregator.Swagger;
using WeatherAggregator.Versioning;



var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("NWS", client =>
{
    client.BaseAddress = new Uri("https://api.weather.gov/");
    client.DefaultRequestHeaders.Add("User-Agent", "WeatherApp/1.0 (you@example.com)");
    client.DefaultRequestHeaders.Add("Accept", "application/geo+json");
});

builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("EcCanada", client =>
{
    client.BaseAddress = new Uri("https://api.weather.gc.ca/");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});
builder.Services.AddSingleton<INwsProvider, NwsProvider>();
builder.Services.AddSingleton<IEnvCanadaProvider, EnvCanadaProvider>();
builder.Services.AddScoped<IWeatherService, WeatherService>();
builder.Services.AddControllers();
builder.Services.AddSwaggerGen();
builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();



builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = ApiVersions.Default;
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true; 

    options.ApiVersionReader = ApiVersionReader.Combine(
        new UrlSegmentApiVersionReader(),                    
        new HeaderApiVersionReader("X-Api-Version"),        
        new QueryStringApiVersionReader("api-version")      
    );
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";      
    options.SubstituteApiVersionInUrl = true; // needed for URL-segment versioning
});

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("weather", limiterOptions =>
    {
        // max 100 requests
        limiterOptions.PermitLimit = 100;
        // per 1 minute
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        // queue up to 50 excess requests
        limiterOptions.QueueLimit = 50;
    });

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

var app = builder.Build();

app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        // One entry per API version in the Swagger UI "Select a definition" dropdown, newest first
        foreach (var description in app.DescribeApiVersions().OrderByDescending(d => d.ApiVersion))
        {
            options.SwaggerEndpoint($"/swagger/{description.GroupName}/swagger.json",
                description.GroupName.ToUpperInvariant());
        }
    });
}
else
{
    app.UseHttpsRedirection();
}
app.MapControllers();
app.Run();
