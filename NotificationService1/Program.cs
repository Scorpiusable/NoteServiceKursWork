using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Serilog;

// Настройка Serilog
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSerilog();

// Подключение к RabbitMQ
var rabbitHost = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";
var factory = new ConnectionFactory { HostName = rabbitHost };
var connection = await factory.CreateConnectionAsync();

// Регистрация
builder.Services.AddSingleton<IConnection>(connection);
builder.Services.AddHostedService<MessageConsumerService>();

// Обработчики
builder.Services.AddScoped<INoteEventHandler<NoteCreatedEvent>, NoteCreatedHandler>();
builder.Services.AddScoped<INoteEventHandler<NoteUpdatedEvent>, NoteUpdatedHandler>();
builder.Services.AddScoped<INoteEventHandler<NoteDeletedEvent>, NoteDeletedHandler>();

var host = builder.Build();
await host.RunAsync();