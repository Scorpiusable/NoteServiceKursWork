using System.Threading;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using Npgsql.EntityFrameworkCore.PostgreSQL;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING") 
                          ?? "Host=localhost;Database=notesdb;Username=postgres;Password=3685";
var appPort = Environment.GetEnvironmentVariable("APP_PORT") ?? "8080";

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// Регистрация ConnectionMultiplexer с повторными попытками подключения к KeyDB
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var keydbConn = Environment.GetEnvironmentVariable("KEYDB_CONNECTION") ?? "localhost:6379";
    var retries = 10;
    while (retries > 0)
    {
        try
        {
            return ConnectionMultiplexer.Connect(keydbConn);
        }
        catch (Exception ex)
        {
            retries--;
            Console.WriteLine($"Waiting for KeyDB... ({retries} retries left). Error: {ex.Message}");
            Thread.Sleep(2000);
        }
    }
    throw new InvalidOperationException("Unable to connect to KeyDB after multiple retries.");
});

builder.Services.AddControllers();
builder.WebHost.UseUrls($"http://*:{appPort}");

var rabbitHost = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";
var factory = new ConnectionFactory { HostName = rabbitHost };

IConnection? rabbitConnection = null;
var rabbitRetries = 10;
while (rabbitRetries > 0)
{
    try
    {
        rabbitConnection = await factory.CreateConnectionAsync();
        break;
    }
    catch (Exception ex)
    {
        rabbitRetries--;
        Console.WriteLine($"Waiting for RabbitMQ... ({rabbitRetries} retries left). Error: {ex.Message}");
        Thread.Sleep(2000);
    }
}
if (rabbitConnection == null)
    throw new InvalidOperationException("Unable to connect to RabbitMQ after multiple retries.");

builder.Services.AddSingleton<IConnection>(rabbitConnection);

var app = builder.Build();
app.MapControllers();

// Ожидание готовности БД
using var scope = app.Services.CreateScope();
var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

var retriesDb = 10;
while (retriesDb > 0)
{
    try
    {
        context.Database.EnsureCreated();
        break;
    }
    catch (Exception ex)
    {
        retriesDb--;
        Console.WriteLine($"Waiting for DB... ({retriesDb} retries left). Error: {ex.Message}");
        Thread.Sleep(2000);
    }
}



if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Run();