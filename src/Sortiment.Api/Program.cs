using Sortiment.Api;

var app = SortimentApi.Build(args);
await SortimentApi.PrepareAsync(app, CancellationToken.None);
await app.RunAsync();
