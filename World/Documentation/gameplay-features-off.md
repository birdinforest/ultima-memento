# 裂隙、海防与通用海战关闭回归

2026-12-24 · 本地隔离服 · [开关用法](../SERVER-OPERATIONS.md#裂隙海防与通用海战)

Memento 分支 `birdinforest-server-dev` 基线 `05b337d2` 加本地未提交玩法源码。此次仅改变服务端，未修改客户端和 Launcher。未接入生产。选取已有 `rift-qa-2599/Saves` 的静态副本，单独复制 WorldLinux.exe、数据和存档，在回环地址 `127.0.0.1:43879` 运行，禁用自动建号、自动外网检测和分析。未复用 2599 的可执行文件软链接，未向 2593、2599 发送测试命令。

## 回归入口和结果

1. 运行时编译完整脚本。第一轮显式设置三个变量为 `off`，第二轮删除这三个环境变量后读回第一轮的存档。两次启动均报告 `GameplayFeatures: RiftExpedition=Off BritainNavalSiege=Off NavalCombat=Off`。
2. 在隔离进程加临时测试脚本，创建普通测试角色和船，放置方尖碑并记录舵手序号。检查命令表、协议处理器、可见军需官，用玩家和 GM 对象直调开局。两轮启动分别通过 12、13 项断言，第二轮多查船主、船名与舱货。另用编译出的脚本程序集核对 18 种模式组合及未设置、非法值两例。权限组合使用测试对象，未逐一开战。
3. 等待日志出现 `You may now play`。首次编译会触发世界重建，单看端口监听过早。两次提前连接均有超时，待世界就绪后重测均成功。
4. 使用 LabSession 7.0.15.1 经 TCP 登录普通角色，发送 `[RiftStart 3`、`[RiftDebug`、`[BritainSiege start`、`[SiegeDebug`，双击方尖碑与舵手。两轮均未开启活动或显示对应活动窗口，旧舵手窗口正常，没有自动装炮。两次登录后采样均收到 0 个海战和 0 个裂隙增强包。由测试脚本调用普通船移动和下锚，验证玩家随船移动、下锚后无法移动。
5. 第一轮保存完成耗时 2.78 秒。按 Items.idx 定位测试船 `0x40000078`，实际落盘 BaseBoat v5。重启后原船从 Sosaria (3052,937,-5) 移到的 (3052,936,-5) 仍正确，原船主、船名与舱内 117 金币保留。比对已有 LargeBoat、MediumDragonBoat、SmallBoat 三类中有主的三艘船，序号、船主和 v8 格式保持。
6. 为解释船只数量变化，另在测试副本记录载入位置与删除调用栈。原样本的 205 个 BaseBoat 派生对象中，201 个无主且位于 Internal (0,0,0)，恰与原有 `Server.Misc.Cleanup.Run` 的清理集合一致。未发现有主船被这次清理删除。该跟踪轮未保存。

## 兼容性与未覆盖项

- 无新增持久化字段，保留 v5–v8 读取顺序。未出现 Bad type 或 Bad serialize。旧环境已有抽象类 NavalAmmoPack 的构造器扫描警告，三个具体弹药包均有公开的 Serial 构造器。此轮未逐件验证所有奖励。
- 本地化提取在副本中运行，和同工具扫描 Git 基线相比，同样有 47 个历史键差异，新增差异 0。未覆盖原目录语言文件。
- 本轮没有使用生产存档。另见[生产存档副本与旧程序回退演练](gameplay-features-production-rollback.md)。未覆盖全量玩家行为、旧客户端图形显示和开启后的双活动联动。GM 模式不隔离地图。开关生效前应先让在途玩家撤离，避免清场后滞留。不能将新程序读取旧档通过视为旧程序可以读取新档。
- 验证依据为临时测试脚本和协议客户端。测试进程已退出。下列清单用于定位当次改动，按服务端脚本路径排序，SHA-256 对各文件原始字节依次拼接后计算。

## 脚本清单

`60916ecd0ce27d18b8ff9d111758f3f00b9c4985f0b6dd42c4b9881206231753`

- `Engines and Systems/Events/BritainSiege/BritainNavalSiege.cs`
- `Engines and Systems/Events/BritainSiege/SiegeChart.cs`
- `Engines and Systems/Events/BritainSiege/SiegeCity.cs`
- `Engines and Systems/Events/BritainSiege/SiegeDebugGump.cs`
- `Engines and Systems/RiftExpedition/RiftExpeditionGumps.cs`
- `Engines and Systems/RiftExpedition/RiftExpeditionItems.cs`
- `Engines and Systems/RiftExpedition/RiftExpeditionManager.cs`
- `Engines and Systems/RiftExpedition/RiftExpeditionPackets.cs`
- `Engines and Systems/RiftExpedition/RiftExpeditionRun.cs`
- `Items/Boats/BaseBoat.cs`
- `Items/Boats/BoatDoor.cs`
- `Items/Boats/Naval/NavalCombatSystem.cs`
- `Items/Boats/Naval/NavalEffectPackets.cs`
- `Items/Boats/Naval/NavalHelmGump.cs`
- `Items/Boats/Naval/NavalRewardItems.cs`
- `Items/Boats/Naval/NavalRewardShopGump.cs`
- `Items/Boats/TillerMan.cs`
- `System/Misc/GameplayFeatures.cs`

## 关键测试输出

```text
Explicit off
PASS defaults
PASS commands
PASS helm off shared 0xCE intact
PASS no public quartermaster
PASS GM cannot bypass
PASS player cannot start
PASS on deck
BOAT 0x40000078 (3052, 937, -5) Sosaria
PASS player logged in
PASS classic tiller no cannon
PASS no event or UI after commands and obelisk
PASS boat moves with player
PASS anchor prevents move
SAVE OK
Gumps 2, naval packets 0, rift packets 0

Restart without overrides
PASS defaults
PASS commands
PASS helm off shared 0xCE intact
PASS no public quartermaster
PASS reload owner name hold 117 gold
PASS GM cannot bypass
PASS player cannot start
PASS on deck
BOAT 0x40000078 (3052, 936, -5) Sosaria
PASS player logged in
PASS classic tiller no cannon
PASS no event or UI after commands and obelisk
PASS boat moves with player
PASS anchor prevents move
Gumps 2, naval packets 0, rift packets 0

```
