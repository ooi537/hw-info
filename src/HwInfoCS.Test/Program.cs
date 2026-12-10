using HwInfoCS.Shared;

// 验证：服务端以"内嵌本地客户端"模式启动，自身机器出现在列表中并支持被拉取
using var server = new ServerService();
server.Start(embedLocalClient: true);
Console.WriteLine("服务端已启动（含内嵌本地客户端），等待本机心跳…");

OnlineClient? online = null;
for (int i = 0; i < 20; i++)
{
    await Task.Delay(500);
    online = server.Clients.Values.FirstOrDefault(c => c.HostName == Environment.MachineName);
    if (online != null) break;
}

if (online == null) { Console.WriteLine("失败：服务端未收到本机心跳 ✗"); Environment.Exit(1); }
Console.WriteLine($"服务端发现本机客户端: {online.HostName} @ {online.Ip}:{online.CmdPort}");

await server.PullAsync(online);

if (online.LastData != null)
{
    Console.WriteLine($"拉取成功 → CPU={online.LastData.Cpu}");
    Console.WriteLine($"          主板={online.LastData.BaseBoard}");
    Console.WriteLine("\n服务端 + 内嵌客户端 同时运行 + 自采集 全链路通过 ✓");
}
else { Console.WriteLine("拉取失败 ✗"); Environment.Exit(1); }
