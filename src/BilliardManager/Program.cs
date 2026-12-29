using BilliardManager.Data;
using BilliardManager.Web;

var app = AppBuilder.Create(args, StoreRegistration.AddPostgres);
await StoreRegistration.InitialiseAsync(app);
app.Run();
