using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);
var config = builder.Configuration;
config.AddUserSecrets<Program>();

builder.Services.AddSingleton(_ =>
    NpgsqlDataSource.Create(config.GetConnectionString("Postgres")!));

builder.Services.AddSingleton<IMongoClient>(_ =>
{
    var settings = MongoClientSettings.FromConnectionString(config.GetConnectionString("MongoDB")!);
    settings.UseTls = true;
    settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
    settings.SslSettings = new SslSettings { ServerCertificateValidationCallback = ValidateCertificate };
    return new MongoClient(settings);
});

builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<IMongoClient>().GetDatabase(config["MongoDB:DatabaseName"]!));

builder.Services.AddTransient<IMigration,CountryMigration>();
builder.Services.AddTransient<IMigration,LanguageMigration>();
builder.Services.AddTransient<IMigration, AgeRatingMigration>();
builder.Services.AddTransient<IMigration, DataSourceMigration>();
builder.Services.AddTransient<IMigration, MetadataMigration>();
builder.Services.AddTransient<IMigration, PersonMigration>();
builder.Services.AddTransient<IMigration, SeasonMigration>();
builder.Services.AddTransient<IMigration, UserMigration>();
builder.Services.AddTransient<IMigration, FriendshipMigration>();

builder.Services.AddTransient<IMigration, RatingMigration>();
builder.Services.AddTransient<IMigration, WatchEventMigration>();
builder.Services.AddTransient<IMigration, ContentMigration>();

builder.Services.AddSingleton<MongoWriter>();

using var host = builder.Build();

var migrations = host.Services.GetServices<IMigration>();

foreach (var migration in migrations.TakeLast(1))
{
    await migration.MigrateAsync();
}
bool ValidateCertificate(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
{
    var hash = certificate?.GetCertHashString(HashAlgorithmName.SHA256);
    if (hash is null || !hash.Equals(config["MongoDB:ServerCertificateSha256"], StringComparison.OrdinalIgnoreCase))
        return false;

    return errors == SslPolicyErrors.None ||
           (errors == SslPolicyErrors.RemoteCertificateChainErrors &&
            chain?.ChainStatus.Length > 0 &&
            chain.ChainStatus.All(s => s.Status == X509ChainStatusFlags.UntrustedRoot));
}
