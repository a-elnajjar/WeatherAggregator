using WeatherAggregator.Services;
using Asp.Versioning;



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

var app = builder.Build();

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
