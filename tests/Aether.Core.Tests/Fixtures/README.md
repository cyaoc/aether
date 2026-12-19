# 协议测试数据

## 设置文件

`settings-v0.6.2.yml`、`settings-v0.6.3.yml`、`settings-v0.6.9.yml`（格式 4 的最后一版）是那一版首次运行写出的设置文件：取那一版 `src/Aether.Core/Settings.cs` 里的 `Template`
（如 `git show v0.6.3:src/Aether.Core/Settings.cs`），去掉每行前面 8 格缩进。设置文件升级测试从它们出发，冻结不改。

## V1 盲盒重建样本

`blind-gift-v1.json` **不是自己的抓包**。以
[BAC 的 SEND_GIFT 示例](https://github.com/pskdje/bilibili-API-collect/blob/cfc5fddcc8a94b74d91970bb5b4eaeb349addc47/docs/live/message_stream.md#L1612-L1714)
为骨架（其中 `blind_gift` 原为 null），按
[调研笔记第 2.1 节](../../../docs/research/blind-box-gift-events.md#21-v1-真实样本)
引用的 Pcrab 第三方日志补入星月盲盒、小蛋糕、单价、投入和时间戳。
仅保留解析和金额核对相关字段；uid、昵称、tid/rnd 换成固定测试值，勋章、接收者及连击嵌套个人信息已裁掉。
礼物榜要的头像 `face`（BAC 示例里有这个字段）和礼物图标 `gift_info.img_basic`（字段取自
[blivedm 的 `SendGiftMessage`](https://github.com/xfgryujk/blivedm/blob/3bf17fe862b8c2fc6bc04c81c3f0c5db95de93d6/blivedm/models/web.py)）
是测试补值，地址为合成，不是真实头像或图标；解码时这两项缺了都按空地址处理，没有抓包说明真实消息一定带。
送礼人的大航海身份 `guard_level`（字段取自同一个 `GiftMessage`，0 非舰队、1 总督、2 提督、3 舰长）样本里没有，
测试按需补值，缺了按 0 处理；没有抓包证明它是本直播间的身份。
测试代码中的多条投递、连击、重复 tid、缺失 tid 和异常字段是合成边界，不能代替真实 V1 验证。
以后获得真实 V1 样本，按下文隐私处理要求另加文件并记录来源，不覆盖此重建样本。

## V2 盲盒重建样本

`Support/BlindGiftV2Fixture.cs` 在测试代码中手工编码 protobuf，不使用产品读取器生成测试数据。
依据 [blivedm PR #86 的公开十连样本](https://github.com/xfgryujk/blivedm/pull/86#issuecomment-5103541545)
重建幸运盲盒开出好运柚叶 1、星光铃铛 8、幸运泡泡 1 的三项；按
[字段号更正](https://github.com/xfgryujk/blivedm/pull/86#issuecomment-5105694004)
编码 `discount_price=6`、`total_coin=7`，投入分别为 5000、40000、5000，开出价值为 2500、41600、1500。
原样本省略的 uid、uname、tid、timestamp、switch 为测试补值，**这不是原始抓包**。
头像 `face`（广播字段 3）和礼物图标 `gift_info.img_basic`（礼物项字段 35 下的字段 1，依据
[blivedm 的 `pb.py`](https://github.com/xfgryujk/blivedm/blob/3bf17fe862b8c2fc6bc04c81c3f0c5db95de93d6/blivedm/models/pb.py)）
同样是合成地址。送礼人的大航海身份（广播字段 5，依据同一个 `pb.py` 的 `SendGiftBroadcast.guard_level`）由测试按需补值。
非 gold、重复 tid、switch=false、坏载荷及未知 wire 字段都是合成边界。
`BlindBoxV2Tests` 通过 `WatchAsync` 验证实际数据库行、日志以及后续消息仍能接收。

## USER_TOAST_MSG_V2 合成样本

`Support/UserToastFixture.cs` 在测试代码里拼 JSON，**这不是抓包**。保留的字段按
[sjh8130/bili_danmaku 的抓包笔记](https://github.com/sjh8130/bili_danmaku/blob/HEAD/Testing.md)
（`USER_TOAST_MSG_V2`，文档更新 2024-08-01）、
[blivedm 的 `UserToastV2Message`](https://github.com/xfgryujk/blivedm/blob/master/blivedm/models/web.py)
和 [blivechat 的 `userToastV2Callback`](https://github.com/xfgryujk/blivechat/blob/master/frontend/src/api/chat/ChatClientDirectWeb.js)
读取的字段取；单月 138000、198000 的价格取自
[BAC 的 USER_TOAST_MSG、GUARD_BUY 示例](https://github.com/pskdje/bilibili-API-collect/blob/master/docs/live/message_stream.md)。
uid、昵称、头像地址和 `payflow_id` 是测试值。
一次买多个月（`num` 大于 1）和 `unit` 不是“月”的推送没有任何公开抓包，按公开字段名和主播提供的 2026-11 价格表合成
（价格表见 [行为参考](../../../docs/reference.md#大航海开通和续费)）；`option.source` 为 2 的那一条也是合成的：
blivedm 的注释说上舰时先推 0 的、再推 2 的，2026-11-27 的 22 次上舰里没有见到。
`UserToastV2Tests` 在解码层覆盖价格表里的各种组合，`GiftRoundTests` 验证进入一轮送礼、重复推送和缺字段时的警告。

## 2026-11-27 上舰真实样本

查 [#427](https://github.com/cyaoc/aether/issues/427) 时，2026-11-27 下午匿名（uid 0，无 SESSDATA，采集流程同下一节）连 B站 在线人数最高的
几十个直播间，抓到 22 次上舰，全是舰长：
`option.source` 为 0 的 18 次，`pay_info.price` 是 138000、168000、1900 或 12 个月的 2016000；为 1 的 4 次，`price` 都是原价
198000，同一秒同一直播间都有一条 `REVENUE_DISPLAY_EFFECT`，弹幕文字是「投喂 舰长一号 x1」，而且不带旧版 `USER_TOAST_MSG`。
22 个 `payflow_id` 都不重复，没有 `source` 为 2 的；提督、总督的没有抓到。

`user-toast-v2-20261127.jsonl` 是从这 22 次里挑的四条，每行一个 `USER_TOAST_MSG_V2` JSON：

| 行 | 是什么 | `source` | `op_type` | `price` | `num` | `toast_msg` 的说法 |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| 1 | 大航海面板，续费价 | 0 | 2 | 168000 | 1 | 开通了舰长 |
| 2 | 礼物面板投喂「舰长一号」，原价 | 1 | 2 | 198000 | 1 | 续费了舰长 |
| 3 | 大航海面板 12 个月，`price` 是总价 | 0 | 2 | 2016000 | 12 | 续费了12个月舰长 |
| 4 | 大航海面板，价格不在价格表里 | 0 | 1 | 1900 | 1 | 开通了舰长（第1天） |

`op_type` 1 的 10 次都是"开通了…第1天"；2 的 12 次里 9 次写"续费了"、3 次写"开通了"（第 1 行就是），不是第一天。
`source` 为 1 的 4 次里 `op_type` 1、2 都有：一号既能开通也能续费。bot 不读 `op_type` 和 `toast_msg`。

**真实捕获后脱敏，不是原始副本：** 买的人的 uid 换成 10001、昵称换成"测试观众"（头像抓到时就是空的）；主播的 uid 换成 10000、
昵称换成"测试主播"、头像清空；`toast_msg` 里的两个昵称跟着换，陪伴天数不是第 1 天的换成 100；`payflow_id`（原为 25 位数字的订单号）
换成 `261127` 加补零的行号；`guard_info` 的 `start_time`、`end_time`（两个相等，是买的那一秒）换成当天零点，`room_guard_count` 换成 100。
其余字段（`guard_info` 的等级和 `op_type`、`pay_info` 的金额、`gift_info`、`effect_info`、`option`）原样保留。
同一秒的 `GUARD_BUY`、`USER_TOAST_MSG`、`REVENUE_DISPLAY_EFFECT` bot 不读，没有收进来。
`UserToastV2Tests` 逐行核对解出的投入、个数和单价，`GiftBoardRecordingTests` 验证第 1、2 行合成礼物榜上的一行舰长；
测试用 `Support/UserToastFixture.cs` 的 `Captured(行)` 取，行号就是上表的。

## 2026-10-05 真实流量

2026-10-05 从用户指定的直播间 `1768506153` 匿名抓取；认证 uid 为 0，
无 SESSDATA。分别用 protover 3 和 2 协商 brotli / zlib。

| 文件 | 捕获内容 | 原始帧 SHA-256 |
| --- | --- | --- |
| danmaku-brotli.bin | `DANMU_MSG`，`达***`：`[dog]运气抵抗有用吗？` | `1c7383eac9241510b6a79c228fe634f8cfc957e5aeadfe3bc29eecfae99d4c55` |
| danmaku-zlib.bin | `DANMU_MSG`，`琴***`：`小姐姐没有帮忙抗的吗[dog]` | `7ed90fba68ebb371562b0cc9f34942d1b229cc376e7653394de52d64f88d985a` |
| multiple-zlib.bin | 一个压缩帧内连续两个 `ENTRY_EFFECT` 包 | `4fec20ef7f376f44bb0183ceefbaf81d4c344400ebf83a848410b8cd0857bc3c` |
| authentication.bin | op 8，`{"code":0}` | `402363f1c668316331a59845ce419b9be5414f00705b034b3a6949ccbd150bc9` |
| heartbeat.bin | op 3，人气值 1 | `c0d1c3a214520a24a8acd4669d13e91c7e87c6887e4a047ed005425634dc9911` |

认证和心跳文件保留原始字节。三个消息文件源于真实捕获，但经过隐私处理，
**不是原始帧的逐字节副本**：弹幕保留原始文字、服务端打码昵称、零 uid，
清空 `info[0]`、`info[2]` 中其余字段以及 `info[3..]` 的头像、哈希、勋章等附加信息；
进场事件清空 `data`（匿名连接的进场事件仍可能返回真实 uid 和昵称）。
处理后保留协议版本、op、seq 和包顺序，更新长度并用原压缩算法重新压缩。
不得把临时目录里的原始帧直接提交。

采集流程：`room_init` → 匿名 `spi` 获取 buvid3 → `nav` 获取 wbi key →
签名 `getDanmuInfo` → 返回服务器的 WSS `/sub` → uid 0 认证 → 每 30 秒心跳。
按 WebSocket EndOfMessage 合并片段后保存消息，解压检查每个内部包的隐私字段。
不保存出站认证包、buvid3 或 token。合成边界样本在测试代码中明确构造，
用于覆盖多个弹幕包、分片、坏长度等不能依赖现场恰好出现的情况。

## 用 Trace 日志抓取直播间消息

1. 把程序实际使用的 `data/aether.yml` 中 `log.level` 改为 `Trace`：

   ```yaml
   log:
     level: Trace
   ```

2. 重启程序，正常连接目标直播间。开发时可在仓库根目录运行
   `dotnet run --project src/Aether.Cli -- watch <房间号>`，也可用 GUI 连接。
   数据目录见 ADR 0002：Debug 构建用仓库根目录下的 `data/`，Release 构建用程序目录下的 `data/`。
3. 查看 `data/logs/<真实房间号>/aether-yyyyMMdd.log`（日期按本地时间）。
   即使输入短房间号，目录名也是解析后的真实房间号。先用普通弹幕确认出现
   `[VRB] ... 直播间消息原始 JSON：{...}`，再采集所需事件。
4. 采集完成后把级别恢复为 `Information` 并重启。Trace 会记录大量含个人信息的消息。

每条成功解析的直播间消息记录一次，包括 bot 尚未处理的 cmd。记录的是解压后的原始 JSON，
不截断、不重新序列化；只移除 JSON 格式中的实际 CR/LF，让每条记录占一行，
字符串内的 `\n`、`\r` 转义保持原样。Debug 及以上级别不记录这些原始 JSON。
无法解析的消息仍只写 Warning，按原有规则最多保留 2KB JSON，不再另记 Trace。
认证包和心跳不是直播间消息，不在此抓取范围。

### 按 cmd 提取

以下命令需要 Python 3。在对应 `data/` 的上级目录执行，替换日志路径；
结果仍保存在被 Git 忽略的 `data/` 内，每行一个 JSON：

```sh
python3 - 'data/logs/7734200/aether-20261009.log' \
  SEND_GIFT SEND_GIFT_V2 COMBO_SEND DANMU_MSG > data/room-messages.jsonl <<'PY'
import json
import sys

commands = set(sys.argv[2:])
with open(sys.argv[1], encoding="utf-8") as log:
    for line in log:
        _, marker, raw = line.partition(" Aether.Core.AetherClient: 直播间消息原始 JSON：")
        if marker and json.loads(raw)["cmd"].split(":", 1)[0] in commands:
            print(raw, end="")
PY
```

参数可只保留需要的 cmd，例如 `SEND_GIFT_V2`。`DANMU_MSG` 也会匹配带版本后缀的 cmd。
脚本按日志类别 `Aether.Core.AetherClient` 匹配；有原始 JSON 却提取不到时，先确认日志里的类别名没变。
只想知道直播间当前推 V1 还是 V2 礼物消息时不必开 Trace：Information 日志会写明。
此方法得到 JSON，不是带包头的 WebSocket 二进制帧；保存为测试数据时应注明捕获日期、
事件背景、cmd 和脱敏范围，合成样本须明确标为合成。

### 提交前隐私处理

沿用上面的隐私规定：**不得直接提交原始日志、提取结果或真实 uid、昵称**。
复制所需样本后，将真实 uid 替换为固定测试值、昵称替换为测试昵称，清除头像、哈希、勋章等
与测试无关的个人信息；检查嵌套字段以及弹幕正文中的个人信息，不保存 cookie、buvid3 或 token。
V2 的 base64/protobuf 载荷也可能含个人信息，不能只修改外层 JSON：需解码、脱敏并重新编码；
尚不能解码检查的载荷仅留本地，不提交。保留待验证字段及其关联关系，检查脱敏后的样本仍能复现行为。

## 2026-10-09 礼物 V2 现场样本

`gifts-v2-20261009.jsonl` 来自直播间 `1775714259` 的登录连接，按接收顺序每行一个
`SEND_GIFT_V2` JSON（载荷在 `data.pb`）。操作与实测边界见
[抓包报告](../../../docs/research/2026-10-09-gift-capture.md)。金额单位为金瓜子。

| 行 | 操作 | 各项礼物及 num | 各项 total_coin | 各项 price |
| --- | --- | --- | --- | --- |
| 1 | 人气票 × 1 | 人气票 1，无 blind_gift | 100 | 100 |
| 2 | 心动盲盒 × 1 | 棉花糖 1 | 15000 | 9000 |
| 3 | 心动盲盒一次送 10 个 | 电影票 1、爱心抱枕 3、棉花糖 6 | 15000、45000、90000 | 2000、16000、9000 |
| 4 | 连击第 1 击 | 棉花糖 1 | 15000 | 9000 |
| 5 | 连击第 2 击 | 爱心抱枕 1 | 15000 | 16000 |

盲盒的 `original_gift_id = 32251`、`original_gift_price = 15000`；五条广播均为
`switch = true`。批量三项的 tid 不同；两次连击的 tid 也不同。六个盲盒礼物项合计
13 个盲盒、投入 195000、开出价值 138000。没有构造未观察到的 V1、重复推送、
`switch = false`、包裹或神秘人消息；这些样本不能代替合成边界测试。

**真实捕获后脱敏、裁剪并重新编码，并非原始字节副本，也非从头合成：**

- 外层仅保留 `cmd` 和 `data.pb`；移除 `danmu`、`dmscore`。
- protobuf 顶层仅保留 uid（字段 1，替换为 10001）、uname（2，替换为“测试观众”）、
  blind_gift（9）、gift_list（10）、switch（11）。删除头像、勋章、财富、sender_uinfo 等其他字段。
- BlindGift 仅保留原本存在的字段 1–7；保留真实盲盒元数据，不补齐原本缺失的字段。
- GiftItem 仅保留字段 1、2、3、5、6、7、8、9、10、11、12、14、36；删除
  receive_user_info、receiver_uinfo、图片、特效和其他字段，不保留未知嵌套载荷。
- tid（9）和 batch_combo_id（12，按上游 proto 命名）统一替换为 `test-id-NN`，
  使用同一映射保持跨消息、跨字段的相等/不等关系；真实标识不进入样本。
- 礼物名称/id、数量、金额、送出时间戳、字段存在性及礼物项顺序保持。
  对保留字段逐项比较，确认重新解码后的业务值与原始捕获一致。

`BlindBoxV2Tests` 已接入这五条样本，验证普通礼物不入库、六个盲盒礼物项的数量、金额和 tid。
这是脱敏样本的离线回放验证，不代表本次新增了现场送礼验证。

## 欢迎动画视频

`welcome.mp4` 是合成的 1 秒 H.264 + AAC 片段，给视频页的 Chrome 播放测试用，不含任何真实用户素材。重新生成：

```sh
ffmpeg -f lavfi -i 'color=c=orange:s=160x90:r=24:d=1' -f lavfi -i 'sine=f=440:d=1' -c:v libx264 -pix_fmt yuv420p -c:a aac -movflags +faststart -shortest welcome.mp4
```

把 `AETHER_TEST_CHROME` 设成 Chrome 可执行文件后运行：

```sh
dotnet test --project tests/Aether.Core.Tests -- --filter-class Aether.Core.Tests.WelcomeAnimationBrowserTests
```

测试和 GUI 走同一条路：先按设置启动网页服务，再带着直播画面功能连接直播间；页面是内置的正式视频页，HTTP/SSE 走真实的本机回环，视频由 Chrome 解码。
只有 B站的 HTTP/WebSocket 用 `WatchHarness` / `EntryV2Fixture` 模拟。Chrome 的自动播放参数模拟推流软件里有声音的自动播放。这不是直播间或推流软件的验收测试。

默认 HTTP 端口那一例还需要当前用户能绑定的 80 端口，没有时报跳过；随机端口那一例只要给了 Chrome 就会跑。
