var builder = Host.CreateApplicationBuilder(args);

// Background jobs (bulk import, ledger check, Merkle root) are added here with Hangfire.

var host = builder.Build();
host.Run();
