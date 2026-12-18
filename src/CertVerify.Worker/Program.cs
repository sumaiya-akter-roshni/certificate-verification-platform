using CertVerify.Application.Common;
using CertVerify.Infrastructure;
using CertVerify.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<ICurrentUser, SystemUser>();
builder.Services.AddLedgerChecks(builder.Configuration);
builder.Services.AddHostedService<DailyLedgerCheck>();

var host = builder.Build();
host.Run();
