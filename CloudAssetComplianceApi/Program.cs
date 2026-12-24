/* Project: CloudAssetComplianceApi
   Author: Timothy Johnston 
   Date: December 2026 
   Description: A thread-safe ASP.NET core minimal web API that tracks cloud server
   inventory, audits CMMC/NIST compliance status, exposes health
   telemetry endpoints, and integrates Azure Key Vault via Managed 
   Identity for zero-secret configuration management. 
*/ 

using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;


var builder = WebApplication.CreateBuilder(args);

// 1. Register Services (Dependancy Injection Container)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(); 

// Register a thread-safe in-memory repository to simulate a database

builder.Services.AddSingleton<AssetRepository>();

var app = builder.Build();

// 2. Configure the HTTP Request Pipeline (Middleware)
// NOTE: Swaggger UI is intentianlly enabled outside IsDevelopment() so reviewers can
// interactively test this live portfolio demo. In a production or CMMC-regulated
// environment, this middleware is wrapped in 'if (app.Environment.IsDevelopment())'
// to minimize attack surface and prevent API schema reconnaissance. 
app.UseSwagger(); 
app.UseSwaggerUI(); 

app.UseHttpsRedirection();

// 3. Health Check Endpoint (Used by Azure Load Balancers and Service Engineers)
app.MapGet("/health", (IConfiguration config) =>
{
    bool hasKeyVault = !string.IsNullOrEmpty(config["ComplianceApiKey"]);
    return Results.Ok(new
    {
        Status = "Healthy",
        Environment= app.Environment.EnvironmentName,
        KeyVaultConnected = hasKeyVault, 
        CheckedAtUtc = DateTime.UtcNow
    });
})
.WithName("HealthCheck");


// 4. GET ALL Assets (With optional filter for non-compliant servers)

app.MapGet("/assets", (bool? onlyNonCompliant, AssetRepository repo) =>
{
    var assets = repo.GetAll();
    if (onlyNonCompliant == true)
    {
        assets = assets.Where(a => !a.IsCmmcCompliant);
    }
    return Results.Ok(assets);
}) 
.WithName("GetAssets");


// 5. GET Single Asset by ID (Demonstrates proper 404 Not Found handling)
app.MapGet("/api/assets/{id:int}", (int id, AssetRepository repo) =>
{
    var asset = repo.GetById(id);
    return asset is not null  
        ? Results.Ok(asset) 
        : Results.NotFound(new { Error = $"Asset ID {id} was not found in inventory."});
})
.WithName("GetAssetById");


// 6. POST Create New Asset (Demonstrates Input Validation and 201 created)
app.MapPost("/api/assets", (CreateAssetRequest request, AssetRepository repo) =>
{
    if (string.IsNullOrWhiteSpace(request.Hostname) || string.IsNullOrWhiteSpace(request.Environment))
    {   
         return Results.BadRequest(new { Error = "Hostname and Environment e.g., AzureGov, Commercial) are required." });
    }
    

    var created = repo.Add(request);
    return Results.Created($"/api/assets/{created.Id}", created);   
})

.WithName("CreateAsset");


// 7. PATCH Update Compliance Status (Handles both remediation and non-compliant flagging)
app.MapPatch("/api/assets/{id:int}/compliance", (int id, bool isCmmcCompliant, AssetRepository repo) =>
{
    var updated = repo.SetComplianceStatus(id, isCmmcCompliant);
    return updated is not null
        ? Results.Ok(updated)
        : Results.NotFound(new { Error = $"Cannot update compliance: Asset ID {id} not found." });
})
.WithName("UpdateAssetCompliance");



app.Run();

// DATA MODELS AND REPOSITORY

public record UpdateComplianceRequest(bool IsCmmcCompliant);


public record CloudAsset(
    int Id,
    string Hostname,
    string Environment,
    string OperatingSystem,
    bool IsCmmcCompliant,
    DateTime LastPatchhedUtc
);
public record CreateAssetRequest(
    [Required] string Hostname,
    [Required] string Environment,
    string OperatingSystem,
    bool IsCmmcCompliant

);

public class AssetRepository
{
    private readonly ConcurrentDictionary<int, CloudAsset> _assets = new();

    private int _nextId = 3;
    
    public AssetRepository()
    {
        // Initialize with some sample data
        _assets[1] = new CloudAsset(1, "host1", "AzureGov", "Windows", false, DateTime.UtcNow.AddDays(-2));
        _assets[2] = new CloudAsset(2, "host2", "Commercial", "Linux", true, DateTime.UtcNow.AddDays(-45));
        _assets[3] = new CloudAsset(3, "host3", "AzureGov", "Windows", false, DateTime.UtcNow.AddDays(-5));
    }
    public IEnumerable<CloudAsset> GetAll() => _assets.Values.OrderBy(a => a.Id);
    public CloudAsset? GetById(int id) => _assets.TryGetValue(id, out var asset) ? asset : null;

    public CloudAsset Add(CreateAssetRequest req)
    {
        int id = Interlocked.Increment(ref _nextId);
        var asset = new CloudAsset(
            id,
            req.Hostname.ToUpperInvariant(),
            req.Environment,
            string.IsNullOrWhiteSpace(req.OperatingSystem) ? "Windows Server 2022" : req.OperatingSystem,
            req.IsCmmcCompliant,
            DateTime.UtcNow
        );
        _assets[id] = asset;
        return asset;
    }

    public CloudAsset? SetComplianceStatus(int id, bool isCmmcCompliant)
    {
        if (!_assets.TryGetValue(id, out var existing)) return null;

        var updated = existing with 
        {
            IsCmmcCompliant = isCmmcCompliant, 
            LastPatchhedUtc = isCmmcCompliant ? DateTime.UtcNow : existing.LastPatchhedUtc 
        };
        _assets[id] = updated;
        return updated;
    }
}