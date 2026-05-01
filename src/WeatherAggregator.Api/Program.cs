using WeatherAggregator.Services;
using Asp.Versioning;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;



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



builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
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
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}
app.MapControllers();
app.Run();
