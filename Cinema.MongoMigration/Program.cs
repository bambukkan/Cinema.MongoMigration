using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration.AddUserSecrets<Program>();

builder.Services.AddSingleton<NpgsqlDataSource>(_ =>
    NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Postgres")!));

var batchSize = builder.Configuration
    .GetValue<int>("Migration:BatchSize");

Console.WriteLine($"Batch size: {batchSize}");

using var host = builder.Build();

var dataSource = host.Services
    .GetRequiredService<NpgsqlDataSource>();

await using var connection = await dataSource.OpenConnectionAsync();

await using var command = new NpgsqlCommand(
    "SELECT COUNT(*) FROM public.content",
    connection);

var count = await command.ExecuteScalarAsync();

Console.WriteLine($"Content count: {count}");