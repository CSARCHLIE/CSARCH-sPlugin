# 🧩 CSARCH’s Plugin（SCP:SL EXILED 插件）

一个基于 EXILED 框架 的 SCP:SL 扩展插件集合，包含多个服务器玩法增强系统。

---

## ⚙️ 插件概述

- 🔫 无限弹药系统与武器数值自定义
- 🗝️ 钥匙卡权限重构
- 🧠 SCP机制扩展与修复
- 🧹 服务器清理优化
- 🧟 SCP特殊行为调整

---

## 📁 项目结构

```
Config.cs
Plugin.cs
API/
 ├── Commands/
 ├── Enums/
 └── UI/
Events/
 ├── EventArgs/
 │   ├── Items/
 │   ├── Player/
 │   ├── SCP/
 │   └── Server/
 └── Handlers/
```

---

## 🚀 功能模块

### 🔫 Infinite Ammo 与 WeaponStats
- 已启用的枪械可在空备弹时触发原版换弹。换枪、死亡、重启回合和卸载会清理额外备弹。
- 排除枪械与当前武器共享弹种时不提供临时备弹。配置了排除项时，无限弹药模块会保留地图弹药，清洁工的弹药清理仍由自己的开关控制。
- 可按枪械类型自定义伤害、散布、穿透、伤害衰减距离，并设置服务端最短射击间隔
- 每把枪在 `WeaponStats.Weapons` 下独立配置；对应 `Enabled: false` 时该枪不会被修改
- 未配置的数值保留默认值。`fire_rate` 用秒/发，对服务端已接收的射击做间隔限制，可降低有效射速；基础穿透值范围为 0 到 1。
- 原版客户端在本地决定发射节奏和后坐力动画。纯服务端插件无法加快客户端射速，也无法改变玩家看到的镜头后坐力或动画；后坐力配置仅写入服务端模块，不能作为可见效果使用。

```yaml
weapon_stats:
  enabled: true
  weapons:
    E11SR:
      enabled: true
      damage: 40
      fire_rate: 0.1
      recoil_up_kick: 0.4
    Com15:
      enabled: false
```

### ⏳ PreRoundLobby
- 候场期间将玩家设为配置角色并传送到配置坐标；游戏倒计时剩余 3 秒时切换为观察者
- 使用 RueI 显示 `Round.LobbyWaitingTime`，计时器尚不可用时显示 `--`。
- 正式角色分配前释放候场角色和提示，强制开局时也由游戏分配正式角色。
- `hide_native_countdown` 只调整服务器场景中的 `StartRound` 对象，客户端可能仍显示原生倒计时。
- 功能默认关闭

```yaml
pre_round_lobby:
  enabled: true
  role: ClassD
  x_position: 0
  y_position: 1000
  z_position: 0
  countdown_text: "<color=white>回合开始倒计时：{time} 秒</color>"
```

### 🗝️ KeycardSystem
- 按门和储物柜的实际权限检查玩家携带的钥匙卡。锁门保持原来的锁定状态，开门时保留当前手持物品。
- 旧配置 `role_keycard_overrides` 保留用于读取已有 YAML，角色本身不会获得虚拟钥匙卡权限。

### 控制台聊天

- 在玩家控制台输入 `.cc 消息`、`.bc 消息` 或 `.ac 消息`，分别发送给全服、当前阵营或在线远程管理人员。
- 阵营和管理员消息只对发送时已在对应接收范围、查看时仍有权限的玩家显示。每名玩家每秒可发送一条消息。

### 🧹 Cleaner
- 清理掉落物
- 优化服务器性能

### 🧟 SCP 相关
- SCP-207 行为修复
- SCP-3114 行为扩展
- SCP 连续 30 秒未受伤且原地静止后，每 0.2 秒恢复 1 点生命值

### 👤 玩家功能
- 为 D 级人员发放钥匙卡
- 将 MTF 列兵的特工卡替换为列兵卡
- 使用 RueI 显示 `玩家名|Lv.等级|本局已进行分:秒|当前角色`，另有阵营生还人数和 SCP 状态 HUD。
- 基金会和科学家查看九尾狐及科学家人数；混沌和 D 级查看分裂者及 D 级人数。SCP 查看存活队友的 HP 和休谟护盾（AHP 栏），SCP-079 显示访问等级和当前／最大电力。观察者不显示阵营状态。

### SQL Server 玩家积分

在 SQL Server 创建目标数据库，然后给服务器进程设置 `CSARCH_SQL_CONNECTION_STRING` 环境变量，或填写插件配置的 `player_progression.connection_string`。插件首次连接会创建下面的表，首次连接的账号需要相应建表权限。此前的积分流水会自动汇总到玩家档案，玩家上线时补录昵称。同服不同端口连接同一数据库即可共享积分。

- 击杀一名其他真人角色获得 5 分，击杀一名 SCP 玩家获得 10 分。正常结算时，本局曾参战且仍在线的玩家各得 3 分，阵亡后留在服务器也算完成对局。
- D 级、科学家和设施保安成功撤离得 20 分。保安在原版撤离区成功撤离后转换为九尾狐列兵。
- 按目标等级计算每级所需积分。Lv.20 为 1000 分，Lv.21 为 1075 分，Lv.50 为 3250 分，Lv.51 为 3345 分，Lv.100 为 8000 分，Lv.101 为 8120 分。
- SQL Server 暂时断开时，奖励先留在 EXILED 配置目录下的 `CSARCH.PlayerProgression/<端口>/`，重新连通后自动补写。连接尚未配置或等级尚未查出时 HUD 显示 `Lv.？`。
- 将本项目针对 Northwood.SCPSL 重新编译的 `lib/RueI.dll` 装入 LabAPI 插件目录，将本插件装入 EXILED 插件目录。候场、控制台聊天和玩家 HUD 都通过 RueI 显示。

---

## 🧠 入口

### Plugin.cs
- 注册 EXILED 事件
- 定义插件信息

### Config.cs

```csharp
public bool Debug { get; set; } = false;
public bool IsEnabled { get; set; } = true;
```

---

## 📌 环境

- SCP:SL
- EXILED 10.0.0-beta1 和 RueI 兼容构建（基于本地 `work/ruei-3.1.2` 源码，使用 LabApi 2.0 和 InventorySystem.Items）
- .NET Framework 4.8.1
- C# 7.3

---

## 🚀 安装

1. 编译 DLL
2. 放入 EXILED Plugins 目录
3. 启动服务器

## 测试服回归

1. 正常倒计时和强制开局各跑一轮，确认候场角色退出、游戏分配正式角色、提示清除。
2. 让同一玩家两次成为 D 级人员，并让 MTF 列兵出生，检查发卡和换卡。分别用符合及不符合权限的钥匙卡测试普通门、锁门和储物柜。
3. 从零备弹换弹，测取消换弹、切枪、死亡和卸载。另测两把共享弹种且其中一把配置排除的情况。
4. 启用一种枪的伤害和射速覆盖，分别测试出生发枪、管理员给枪、拾取和切枪。单独配置一个后坐力字段时，其余字段保留现有值。
5. 让不同阵营的玩家和有远程管理权限的玩家测试三个聊天频道。换阵营、重开回合和卸载后检查旧消息及提示是否清除。
6. 在清理任务运行、轻收容电梯封锁、SCP 停下回血时分别重启回合或重载，检查状态是否正确清理或恢复。

---

## ⚠️ 注意

- 无限弹药影响平衡
- KeycardSystem 会改变原版门逻辑
- 建议测试服先用


### 数据库徽章和远程管理组

| 表 | 内容 |
| --- | --- |
| `dbo.CSARCH_PlayerProfiles` | `UserId`、`Steam64Id`、`PlayerName`、`Level`、`Points` 和 `LastSeenUtc`。等级由 SQL Server 按积分计算。非 Steam 账号的 `Steam64Id` 留空。 |
| `dbo.CSARCH_PlayerPointAwards` | 每笔积分流水，使用奖励 ID 防止重试时重复加分。 |
| `dbo.CSARCH_PlayerAssignments` | 按 Steam64 ID 保存可选的 `BadgeText`、`BadgeColor` 和 `RemoteAdminGroup`。 |

先在服务器原版远程管理配置中定义权限组，再把可由数据库发放的组名加入插件的 `player_progression.allowed_database_remote_admin_groups`。默认列表为空。数据库账号应只对分配表有读取权限，使用单独的管理员账号维护此表。徽章颜色使用游戏内置颜色名，颜色留空时使用默认色。

```sql
DECLARE @steam64 bigint = 76561198000000000;
UPDATE dbo.CSARCH_PlayerAssignments
SET BadgeText = N'SITE27 成员', BadgeColor = N'cyan', RemoteAdminGroup = N'moderator'
WHERE Steam64Id = @steam64;

IF @@ROWCOUNT = 0
    INSERT INTO dbo.CSARCH_PlayerAssignments (Steam64Id, BadgeText, BadgeColor, RemoteAdminGroup)
    VALUES (@steam64, N'SITE27 成员', N'cyan', N'moderator');
```

如需撤销数据库管理员权限并保留徽章，单独执行：

```sql
UPDATE dbo.CSARCH_PlayerAssignments
SET RemoteAdminGroup = NULL
WHERE Steam64Id = 76561198000000000;
```

数据库授权只对在线认证的 Steam 玩家生效，约每 5 秒读取变更。保留已有本地管理组和全局权限，数据库组不写入本地权限文件。分配数据超过 30 秒未刷新时，插件撤下其管理的权限和徽章；已存在的本地或全局徽章优先。
