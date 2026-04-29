using WeatherAggregator.Services;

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

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapControllers();
app.Run();
