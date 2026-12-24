# Server operations（WorldLinux.exe）

本文件与 `WorldLinux.exe` 同目录，说明在本机启动、停止与重启 Ultima Memento 游戏服时常用的 shell 命令。

## 运行前说明

- **工作目录：** 请在 **`World/`** 下执行 `mono WorldLinux.exe`，使 `Core.BaseDirectory` 与进程当前目录一致（`.env`、存档路径等按设计相对于本目录解析）。不要在未确认 BaseDirectory 行为的情况下从仓库根目录随意启动。
- **运行时：** Linux / macOS 使用 **Mono** 运行本程序；Windows 使用项目内的 Windows 编译产物（此处不展开）。
- **二进制位置：** `World/WorldLinux.exe`（由 `World/Source` 下对应编译脚本生成）。

## 启动服务器

### 本机全功能开发服（macOS / Linux）

在 Memento 仓库根目录用交互式终端运行以下命令。需要 Python 3.8+、Mono SDK（`mono`、`mcs`）、已安装的 Roslyn 运行时编译器、游戏数据和 HQ41-Stillheart 地图补丁。

```sh
./World/build-and-run-all-features-dev.py
```

脚本先校验 FE 地图补丁，再编译当前工作区的服务端核心，启动 Mono 加载玩法脚本。它只在子进程中开启 FE 任务、裂隙、不列颠海防战和通用海战。检查日志中的 `GameplayFeatures: RiftExpedition=On BritainNavalSiege=On NavalCombat=On` 以及 `Listening: 127.0.0.1:2600`。不需要修改 .env 或部署配置。常规启动仍按下文的默认关闭策略执行。

1. **首次启动**。在 `DevOwner` 提示下设置本地测试专用密码，8–24 个非空格可打印 ASCII 字符，输入不回显。等待 `You may now play Memento Local Dev!`。账号、存档、备份与脚本缓存保存在 Git 忽略的 `World/.dev-all-features/`。初始世界为空，独立于 2599 裂隙服和 `World/Saves/`。
2. **客户端**。使用 `expedition-client-dev` 从 `6eab308a6` 起的构建。选择 `127.0.0.1` 和端口 `2600`，或在客户端启动参数加 `-ip 127.0.0.1 -port 2600`。保留增强包默认设置。若手动禁用过，关闭客户端后检查该服务器的 `server_settings.json` 中 `enable_enhanced_packets` 是否为 `true`。普通测试号和 DevOwner 使用不同账号。
3. **初始化与测试**。首次用 DevOwner 建立角色，在聊天栏运行一次 `[BuildWorld`，等重建结束后输入 `[Save`。通过「更多 + → 开发者」选择「裂隙调试 (GM)」或「海防战调试 (GM)」。普通玩家可双击已放置的裂隙方尖碑，通用海战通过自己的船和舵手测试。开启海防功能不会立即开始一场海防战。
4. **停服**。在服务端控制台输入 `shutdown`，确认 `Save done`。下次用同一脚本启动即可沿用测试世界。不要把全开后写入的新版船舶存档复制回旧版服务器。

### 生产机的 systemd 启动流程

在生产机的 `/root/ultima-memento/World` 目录执行 `./startup.sh`。以下脚本由生产机维护，请同时保留。

- `startup.sh` 启动 `memento-world.service`，在 300 秒内检查心跳 PID、实例标识和序号。确认同一实例的心跳递增后才启动 `memento-watchdog.service`。超时后游戏进程可能仍在运行，应先检查日志。
- `run-world.sh` 是游戏服务的 `ExecStart`。它设置 FE 和心跳变量，连接控制台管道，再用 Mono 运行游戏。单独执行它会绕过服务管理。
- `stop.sh` 先停 watchdog，再停游戏，不负责保存。先在游戏内保存，确认本次日志出现 `Save done` 再停服。旧版控制台的保存命令可能与世界更新并发，生产维护请使用游戏内保存和上述脚本。

生产 watchdog 的启动宽限和超时均为 240 秒，启用了 `--restart-world`。下文的手工启动和仅告警示例用于独立实例。不要在生产服旁再启动第二个实例。检查两个服务的状态、日志中出现的 `You may now play` 以及同一游戏 PID 的心跳持续递增。

### 裂隙、海防与通用海战

进程启动时读取三个环境变量。未设置时关闭，无法识别的值按关闭处理并记录警告。修改后按上面的正常流程重启对应实例，再查看 `GameplayFeatures:` 日志。已运行的服务器不会热切换。

| 变量 | 取值 | 生效范围 |
|---|---|---|
| `UO_RIFT_EXPEDITION` | `off` / `gm` / `on` | 裂隙命令、方尖碑、开局、协战和增强包 |
| `UO_BRITAIN_NAVAL_SIEGE` | `off` / `gm` / `on` | 军需官、海防活动、海图和活动奖励。依赖通用海战 |
| `UO_NAVAL_COMBAT` | `off` / `on` | 通用舵控、火炮、舰船伤害和新版船舶存档 |

`gm` 限制活动入口和操作权限，场景仍位于共享世界。海防为 `gm` 时也必须开通用海战，全服普通船只就会使用新舵控。仅测试裂隙时只开第一个变量即可。只开通用海战不会自动开启海防。开启海防但未开通用海战时，日志会报告依赖并保持海防关闭。

以下是进程环境示例。生产机沿用已有启动脚本，勿在同一存档目录另开服务。

```sh
export UO_RIFT_EXPEDITION=off
export UO_BRITAIN_NAVAL_SIEGE=off
export UO_NAVAL_COMBAT=off
```

停用前让玩家撤离裂隙，结束海防，保存并备份。关停后旧方尖碑不响应，军需官移到内部地图，活动临时敌人与地面补给会清理。客户端开发菜单仍可见，服务端不注册关闭的活动命令。普通新船在海战关闭时写入 v5，已有 v6–v8 船保持原版本。开启通用海战后船只保存为 v8。**关开关不能把存档降级**，旧程序还可能缺少新增物品类型。回退需同时核对程序和配套存档。

[关闭状态回归记录](Documentation/gameplay-features-off.md) · [生产存档副本和回退演练](Documentation/gameplay-features-production-rollback.md)

### Expedition 的 Frost and Ember 正式服

在 `World/` 中先检查待部署的 FE 补丁目录。两次西迁的 map1 地表差异均为 242 块，静态差异从 267 块增至 268 块。地表计数无法区分两版，静态计数也不足以确认内容一致。下列检查将两张地图各五个差异文件、TileData 基础哈希和永心遗物补丁逐一与 [发行哈希](Source/Tools/fe-patch-sha256.json) 比对。未通过时停止部署，核对 Launcher 的同名清单与安装数据。目录名可以自定。

```bash
cd /Users/forrrest/projects/UO-Memento/ultima-memento/World
patch=Data/Files/FrostAndEmber-HQ41-Stillheart
python3 -B Source/Tools/verify-fe-patch.py "$patch" &&
  UO_FE_QUEST_ENABLED=1 UO_FE_MAP_PATCH_DIRECTORY="$patch" mono WorldLinux.exe
```

隔离服只验证单图时，给校验命令追加 `--map 1` 或 `--map 3`，目录内需保留对应五个地图文件和两个公共文件，另一张图的差异文件应全部移除。不开启 FE 时无需运行此检查。此检查独立于服务端进程，直接执行二进制会跳过它。

第二次西迁后的总部中心为 (2844,1063)，Elira 办公室为 (2838,1055,45)。新端通过扩展子命令 6 分别声明 Sosaria 4 和 Serpent Island 8。旧版 1、2 及缺少对应声明的连接看到围栏，旧总部位置恢复原有通行。每次重连重新判断。围栏按原版地形摆放，移动、传送与相关入口由服务端单独限制。测试时可在 (2860,1059,0) 向西走到边界，旧端停在 X2859，新端可达 X2858。

旧端围栏、支架和提示牌只按连接发送，不注册到世界物品集合，不写入存档。登录等待地图声明一秒后，缺少当前地图能力的连接才会收到视距内的标记。随后补报对应能力、离开视距或换图时会撤回标记。通行限制由服务端独立执行。总部永久招牌、门、NPC 和任务仍走原来的存档流程。

升级前保留匹配旧程序和地图的存档备份。旧档中的 `Server.Items.FrostAndEmberExcavationMarker` 仅为装饰，加载时按类型精确跳过，下次正常保存后不再包含该类型。无需手改存档。若其他类型报错，停止升级并排查。不要接受批量删除提示。回退到旧版实体围栏实现后，旧脚本可再次创建围栏。

本次同时改动了核心和脚本，部署时需重新编译主程序并同步脚本。验收时用无补丁端与带 HQ41 补丁的客户端分别登录，在总部东侧对照围栏、提示牌点击和通行。保存后重新加载同一份隔离存档，确认围栏未持久化且两端仍能按各自地图能力显示。

正式服使用 `World/Saves/`，客户端游戏数据使用 `/Users/forrrest/projects/UO-Memento/Client/Data Files/`。FE 地图及 tiledata 差异文件位于 `World/Data/Files/FrostAndEmber-HQ41-Stillheart/`，该目录是本机部署产物，不由 Git 提交。首次启用会在指定区域添加 FE 人物和互动布置，并将旧强盗寨子符合条件的刷怪点转换；Britain 总部覆盖区的六个旧工作点和一个宠物生成标记是按精确坐标清理的目标。首次部署的两个水点高度匹配有误，修复后的代码须重启才会处理其可能的残留；详情见 `Source/Tools/fe-map1-audit.md`。原有任务进度字段保留，FE 任务另行追加到角色存档和任务日志。启用前应备份 `World/Saves/`；停用环境变量不能自动恢复已保存的世界实体或已升级的角色存档。

2026-11-30 接入前的本机备份：`/Users/forrrest/projects/UO-Memento/fe-production-backups/2026-11-30-pre-fe/`。正式服代码提交：`5ce2c82c`。两个 FE 专用 worktree 仍用于后续开发和验证。

前台运行（输出在终端）：

```bash
cd /path/to/ultima-memento/World
mono WorldLinux.exe
```

将标准输出与错误写入日志文件（与常见 `server-start.log` 用法一致）：

```bash
cd /path/to/ultima-memento/World
mono WorldLinux.exe > server-start.log 2>&1
```

后台运行（关闭终端后仍保留进程，示例使用 `nohup`）：

```bash
cd /path/to/ultima-memento/World
nohup mono WorldLinux.exe > server-start.log 2>&1 &
```

可选环境变量与密钥：参见同目录下的 `.env.example`；不要将含密钥的 `.env` 提交到版本库。

## 停止服务器（含崩溃后清理）

先查看是否仍有 `WorldLinux` 相关进程：

```bash
pgrep -fl WorldLinux
```

或使用：

```bash
ps aux | grep -i WorldLinux | grep -v grep
```

**正常结束（建议先试）：** 向进程发送 `TERM`，便于托管代码做收尾：

```bash
pkill -TERM -f WorldLinux.exe
```

等待数秒；若进程仍在，**强制结束：**

```bash
pkill -KILL -f WorldLinux.exe
```

若系统上进程名不同，可用上面 `pgrep` / `ps` 得到的 **PID** 执行：

```bash
kill -TERM <PID>
# 仍不退出时：
kill -9 <PID>
```

## 崩溃后重启（典型流程）

1. 确认旧进程已结束（`pgrep -fl WorldLinux` 无输出或只剩 grep 自身）。
2. 在 `World/` 下重新启动（见上文「启动服务器」）。

示例（前台 + 日志）：

```bash
cd /path/to/ultima-memento/World
pkill -KILL -f WorldLinux.exe 2>/dev/null
mono WorldLinux.exe > server-start.log 2>&1
```

## 生产服临时网络包诊断

`PacketReader.Trace()` 默认关闭。排查未处理的客户端数据包时，可短时开启。它只记录触发 Trace 的数据包，可能包含客户端地址和原始内容。限制日志访问，留意磁盘空间，不要提交或公开原始日志。

1. 在生产机进入 `/root/ultima-memento/World`，编辑该目录的 `.env`。保留其他配置，添加或更新唯一一行 `UO_ENABLE_PACKET_TRACING=true`。进程已有的环境变量优先于 `.env`，如有冲突，检查 systemd 和 `run-world.sh`。
2. 该开关需要重启。安排维护窗口，在游戏内保存并从日志确认本次出现 `Save done` 后，执行下方命令。未完成存档时不要停服。
3. 复现问题后，检查 `Packets.log` 的大小和修改时间。只有触发未处理包时才会创建或追加，正常连接可能没有记录。
4. 排查完成后改为 `UO_ENABLE_PACKET_TRACING=false` 或删除该配置，再次保存、确认并重启。旧日志不会自动删除，按需安全清理。

```bash
cd /root/ultima-memento/World
# 已确认本次存档完成后执行
./stop.sh && ./startup.sh
systemctl is-active memento-world memento-watchdog
journalctl -u memento-world -u memento-watchdog --since '5 minutes ago' --no-pager
stat -c '%s bytes %y' Packets.log
```

生产机的 `startup.sh` 通过 systemd 启动游戏，确认新进程心跳递增后再启动 watchdog。游戏服务实际执行 `run-world.sh`，其中导出 `UO_FE_QUEST_ENABLED=1` 和 `UO_FE_MAP_PATCH_DIRECTORY=Data/Files/FrostAndEmber-HQ41-Stillheart`。仅在调用 systemctl 的终端中 export 不会传给游戏服务。

## 头骨清理诊断（存档后卡顿）

Champion 头骨清理在开服时运行一次，之后每小时运行一次。它和自动存档都在游戏主线程执行。如果两者相继运行，`Save done` 后可能紧接着出现清理日志。使用上文的启动命令将标准输出和错误写入 `server-start.log`，再用以下命令查看相关记录。

```bash
grep -nE 'AutoSave:|Save done|\[Champion System\]' server-start.log | tail -n 40
```

| 日志 | 含义 |
| --- | --- |
| `Cleaning up expired skulls` | 清理回调开始，尚未扫描。 |
| `Skull scan complete` | 扫描完成。记录世界物品总数、匹配的未删除头骨数量、扫描和生成头骨列表的耗时。 |
| `Skull deletion complete` | 记录已返回的 `Delete()` 调用次数和累计耗时。 |
| `Skull property refresh complete` | 记录已返回的 `InvalidateProperties()` 调用次数和累计耗时。 |

所有耗时以毫秒记录。删除和属性刷新沿用原来的逐件处理顺序，两条汇总都在循环结束后输出。如果只看到清理开始，先检查扫描期间的主线程栈。如果扫描已经完成但两个汇总都缺失，先检查逐件处理期间的主线程栈，以区分删除和属性刷新。如果两条汇总都已打印且游戏仍无响应，继续检查随后的主线程任务。故障报告应保留同一轮存档前后的日志，并在重启前尽可能采集主线程栈。

## 主循环超时监测（仅告警）

服务器完成一轮定时器、网络处理和发送后才更新心跳，最多每 5 秒写一次。独立监测进程每 5 秒检查一次序号，默认给开服 300 秒，收到推进的心跳后改用 120 秒超时。一次连续超时只写一条 `WARNING`，心跳恢复后才会对下一次超时告警。SMTP 配置缺失或无效时，监测照常启动并持续记录本地告警。有有效配置时，超时还会发送邮件。中继暂时不可用时，本地告警照常写入，邮件每 60 秒重试。待发送邮件和去重状态保存在监测进程内存中。

### 启动

重新编译 `WorldLinux.exe` 后，在游戏服所在主机打开两个终端。为每个游戏服实例使用独立的、本机可写的心跳路径。两个终端应以同一运维帐号运行。

游戏服终端，从 `World/` 目录运行：

```bash
install -d -m 700 "$HOME/.memento-watchdog"
export UO_WATCHDOG_HEARTBEAT="$HOME/.memento-watchdog/world.heartbeat"
mono WorldLinux.exe > server-start.log 2>&1
```

监测终端也从 `World/` 目录运行。下面的启动命令只需要心跳文件路径，SMTP 是可选配置。

```bash
python3 Source/Tools/world_watchdog.py --heartbeat "$HOME/.memento-watchdog/world.heartbeat" >> watchdog.log 2>&1
```

需要邮件告警时，先在监测进程的环境中配置可用的 SMTP 中继和授权的发件地址，再启动或重启监测进程。若中继要求认证，通过宿主机的密钥配置注入 `UO_WATCHDOG_SMTP_USER` 和 `UO_WATCHDOG_SMTP_PASSWORD`。默认使用 STARTTLS 和端口 587。隐式 TLS 用 `UO_WATCHDOG_SMTP_MODE=ssl`，默认端口 465。通过 `UO_WATCHDOG_SMTP_PORT` 可覆盖端口。无认证的本机中继可用 `local` 模式和回环地址。

```bash
export UO_WATCHDOG_SMTP_HOST=smtp.example.com
export UO_WATCHDOG_SMTP_FROM=alerts@example.com
export UO_WATCHDOG_SMTP_TO=birdinforest@gmail.com
```

监测进程只在启动时读取 SMTP 环境变量。补齐或修正配置后，只需重启监测进程。本地告警模式期间的历史告警保留在日志里，不会补发邮件。

建议由宿主机的服务管理器分别托管游戏服和监测进程。计划停服时先停监测进程。超时时监测进程只记录告警和发送邮件，游戏服由值班人员处理。阈值可通过 `--timeout`、`--startup-grace` 和 `--poll-interval` 调整，正常启动、备份和存档停顿应留有余量。

### 验证

**仅本地告警。** 在 `World/` 下用一个没有游戏服写入的临时心跳路径启动监测，避免影响在线实例。

```bash
watchdog_test_dir=$(mktemp -d)
env -u UO_WATCHDOG_SMTP_HOST -u UO_WATCHDOG_SMTP_FROM python3 Source/Tools/world_watchdog.py --heartbeat "$watchdog_test_dir/world.heartbeat" --startup-grace 3 --timeout 3 --poll-interval 1
```

启动时应出现 `Email alerts disabled; continuing with local alerts`。约 3 秒后应出现 `no advancing heartbeat during startup grace`，监测进程继续运行，同一次超时只记一条。按 Ctrl+C 结束测试。也可以为测试进程传入 SMTP 主机、合法发件地址和 `UO_WATCHDOG_SMTP_PORT=invalid`，确认配置有误时仍会出现本地超时告警。

**邮件告警。** 配好 SMTP 并重启监测进程后，验证以下流程。

1. 在监测终端使用相同 SMTP 配置运行 `python3 Source/Tools/world_watchdog.py --test-email`。日志中的 `SMTP accepted` 表示中继已接收，再确认收件箱收到测试邮件。 SMTP 配置缺失、无效或投递失败时，测试命令会返回非零状态。
2. 正常启动时，检查 `watchdog.log` 出现 `main loop heartbeat detected`。读取心跳文件两次，确认第三列序号增长。
3. 只在可丢弃的测试实例上，用 `--timeout 20 --startup-grace 300 --poll-interval 2` 启动监测。确认测试游戏服的 PID 后，对它执行 `kill -STOP <测试游戏服PID>`。等待超过 20 秒，确认出现一条 `WARNING` 和一封告警邮件，测试游戏服 PID 仍然存在。继续等一个超时周期，确认没有重复告警。
4. 用 `kill -CONT <测试游戏服PID>` 恢复测试进程，确认日志出现 `heartbeat recovered`。再次短暂停住该实例，确认下一次超时会重新告警；结束测试前恢复进程。

## 服务器命令
### 刷新岛屿地城复活祭坛

```text
[IslandShrines
```

- 权限：`Administrator`。
- 作用：从常规 `World/Data/Decoration/*.cfg` 中读取标记为 `IslandDungeonShrine` 的条目，只替换这批岛屿地城复活祭坛，不重建其他世界装饰。
- 幂等性：命令会先删除同一地图、坐标和祭坛类型的旧装饰实例，再生成配置中的实例，可重复执行而不会持续叠加。
- 与 `[Decorate]` 的关系：祭坛仍属于普通装饰配置，完整执行 `[Decorate]` 时仍会生成。
- 存档：命令不会自动执行世界保存。是否保存由在线服务器的运维人员根据部署流程决定。
- 仓库编辑：仅修改装饰配置时，不需要为了验证而启动本地服务器、执行本命令或改写 `World/Saves/`。

### Reload 中文化
[locreload          # 重读全部 locale JSON + quest-composite 表
[locreload opl      # 同上，并刷新双语物品 tooltip 缓存
[lr                 # 别名

### 查看角色装备
[viewequip

### 查看&修改角色属性增强

常用语修复角色身上挂着孤儿装备，导致虽然没有穿装备，但是保留属性和技能增强的bug。
可尝试使用下面两个直接重置数值：
[FixStatMods
[FixSkillMods
TODO: 确认重启服务器是否可以修复这个问题。因为在启动服务器后，角色登录时，所有装备增益都是会重新计算的。

DumpStatMods [DumpStatMods → 点目标
列出所有 StatMod（name / type / offset），并显示 Raw 与 Effective 属性

DumpSkillMods
[DumpSkillMods → 点目标
列出所有 SkillMod（类型、技能、数值、relative）

AddStatMod / SetStatMod
[AddStatMod Dex -12 0x40001234Dex 或 [AddStatMod Dex 5
Str|Dex|Int、offset、可选 modName、可选 minutes（0=永久）

RemoveStatMod
[RemoveStatMod 0x40001234Dex → 点目标
按精确名称删除

ClearStatMods
[ClearStatMods / [ClearStatMods Dex / [ClearStatMods all
清除全部或指定属性类型的 mod

FixStatMods
[FixStatMods → 点目标
清除全部 StatMod，再按当前身上装备重新加（修 orphan mod）

AddSkillMod / SetSkillMod
[AddSkillMod Magery 10 或 [AddSkillMod Magery 5 false
添加 DefaultSkillMod；第三参数 relative，默认 true

RemoveSkillMod
[RemoveSkillMod Magery → 点目标
移除该技能的所有 SkillMod

ClearSkillMods
[ClearSkillMods / [ClearSkillMods Magery
清除全部或指定技能

FixSkillMods
[FixSkillMods → 点目标
清除全部 SkillMod，再从装备重新应用 AOS 技能加成

## 其它常用 CLI 标志（简述）

本地化回归自检会在加载流程中执行并退出，不进入长时间游戏循环。仓库内权威说明见：

`World/Documentation/localization-regression-testing.md`

示例：

```bash
cd /path/to/ultima-memento/World
mono WorldLinux.exe -localization-regression
# 等价别名：
mono WorldLinux.exe -locreg
```

也可用仓库根目录脚本（以你环境中的路径为准）：

```bash
bash World/Source/Tools/run_localization_regression.sh
```

## 文档与工程约定

更完整的构建、本地化与 agent 边界说明见仓库根目录 **`AGENTS.md`**。
