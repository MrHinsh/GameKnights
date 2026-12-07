// Local development only: Bicep in infra/ is the source of truth for Azure.
var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("sql")
    .WithLifetime(ContainerLifetime.Persistent);
var db = sql.AddDatabase("club");

// SMTP catcher so no real email leaves a developer's machine.
var mail = builder.AddContainer("mail", "rnwood/smtp4dev")
    .WithHttpEndpoint(targetPort: 80, name: "ui")
    .WithEndpoint(targetPort: 25, name: "smtp", scheme: "tcp");

builder.AddDotnetProject("app", "../App/App.csproj")
    .WithReference(db)
    .WaitFor(db)
    .WithEnvironment("Email__SmtpHost", mail.GetEndpoint("smtp").Property(EndpointProperty.Host))
    .WithEnvironment("Email__SmtpPort", mail.GetEndpoint("smtp").Property(EndpointProperty.Port))
    .WithEnvironment("Bgg__UseRecordedStub", "true")
    .WithEnvironment("Auth__UseDevelopmentSignIn", "true")
    .WithExternalHttpEndpoints();

builder.Build().Run();
