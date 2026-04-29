using WeatherAggregator;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("NWS", client =>
{
    client.BaseAddress = new Uri("https://api.weather.gov/");
    client.DefaultRequestHeaders.Add("User-Agent", "WeatherApp/1.0 (you@example.com)");
    client.DefaultRequestHeaders.Add("Accept", "application/geo+json");
})
.AddStandardResilienceHandler();

builder.Services.AddHttpClient("EnvCanada", client =>
{
    client.BaseAddress = new Uri("https://api.weather.gc.ca/");
    client.DefaultRequestHeaders.Add("User-Agent", "WeatherApp/1.0");
})
.AddStandardResilienceHandler();

builder.Services.AddMemoryCache();
builder.Services.AddScoped<IWeatherService, WeatherService>();
builder.Services.AddControllers();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Docker"))
{
    app.UseHttpsRedirection();
}
app.MapControllers();
app.Run();
