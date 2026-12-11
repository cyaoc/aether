# 桌宠页

The 桌宠 (GLOSSARY) plays on this page, a browser source in a corner of the stream. Core tells it what happens on
`/desktop-pet/events` (`DesktopPet.cs`); the page decides what to play.

## shows.json, the 演出表

Every 演出 of the 桌宠, her 日常小动作 and 心情, in one table that Core (`ShowTable.cs`), the GUI's 桌宠 page and this page all
read; the page fetches it as `/desktop-pet/shows.json`. A new 演出, such as PK, is a few more rows here and her lines in each
character's `character.json`; settings know it by its id and play it unless it is turned off, so it needs no settings upgrade.

| Section | What |
|---|---|
| `groups` | `id`, `label` and, for a group of 演出, `note`: the groups the GUI lists 演出 and kinds of lines under, in this order (`mood`, `daily` and `mishap` hold 心情, 日常小动作 and their mishaps' lines; `chestGame` and `prankster` hold hers and the 捣蛋鬼's in a 宝箱小游戏 来访) |
| `shows` | A row for each 演出, 日常小动作 and 心情: `id`; `group`; `label`; `tier`, its 演出档 (`SS`, `S`, `A`, `B`, `C`, `D`); `lines`, the ids of the kinds of lines it says; `tests`, what a 试演 of it chooses, each a key of `variants` or `null` for the row itself, none for a row that has no 试演; and, for a 演出 the GUI switches by group, `note`, when it plays, where `{mid}`, `{big}` and `{big-1}` stand for the 中礼物 and 大礼物 thresholds in 电池 |
| `lines` | A row for each kind of line: `id`, which settings and `character.json` key lines by; `group`; `label`; `note`, when she says it; `placeholders`, the names a line may hold in braces |
| `variants` | The label of each 试演 variant: a blind box's ending (`Gain`, `Even`, `Loss`, as Core tells a 一轮盲盒's result, and `Jackpot`), a 盲盒查询's result (the same three and `None`, no record), a 日常小动作's `Mishap`, a lottery's step, a PK's 双倍挑战 (`Done`, `Failed`), 中途比分 (`Overtake`, `Overtaken` for the lead changing hands, `PullAhead`, `FallBehind` for one side at twice the other's, `CloseIn`, `CaughtUp` for the gap down to a tenth) and ending (`BigWin`, `Win`, `NarrowWin`, `Draw`, `NarrowLoss`, `Lose`, `BigLoss`; its 输 is `Lose`, and its lines `pkLose`, because `Loss` is a blind box's 亏了 and a variant has one label) |

Rows of the group `mood` cannot be turned off: a 心情 comes of how quiet the room has been, and `desktop_pet.*_minutes` of 0
keeps her out of it. Nor can the group `chestGame`, the endings of a 宝箱小游戏 来访 (`pranksterKnocked` on an empty chest,
`chestKept`, `chestRobbed`): a 来访 plays whole or not at all, so they have no 试演 and the GUI's 演出 tab does not list them.
What she and the 捣蛋鬼 say while it is on the page (`chestFell`, `pranksterHit`, `herHit`, `herPelted` and the group
`prankster`) is said in no row: a 来访 is no 演出. Every other row can be turned off, by its id in `desktop_pet.shows_off`.

## What the page is told

The `state` event, while the 桌宠 is on, carries `settings` and `lines` beside the room, the lottery and the 礼物榜, and comes
again whenever settings are saved:

| Field | What |
|---|---|
| `settings.off` | Ids of the rows turned off: a 演出 turned off does not play, nor does a lower one in its place |
| `settings.midGift`, `settings.bigGift` | The 中礼物 and 大礼物 thresholds in 金瓜子, as the gift rounds' amounts are; blind box rounds use them too |
| `settings.boredMinutes`, `settings.gloomyMinutes`, `settings.sleepyMinutes` | Quiet minutes before 无聊, 沮丧 and 犯困; 0 never |
| `settings.dailyMinSeconds`, `settings.dailyMaxSeconds` | How long she waits, at random between the two, before each 日常小动作 |
| `settings.mishapPercent` | The chance, 0 to 100, that a 日常小动作 goes wrong |
| `settings.pranksterMinutes` | The most minutes between the 捣蛋鬼's own 来访, counted from the last one's end; 0 only when the streamer 叫它来 |
| `settings.luckyPercent` | The chance, 0 to 100, that a 纸团 thrown in the tug is a 幸运纸团; 0 never |
| `lines` | The current character's lines by kind: hers, with each kind the streamer changed replaced |
| `pk` | Whether the streamer is in a PK, from its match (`PK_BATTLE_PRE_NEW`), 10 seconds before it is fought, by the PK messages' commands (`DanmakuProtocol.cs`) and a `PK_INFO` while its status says one goes on (101, 201, 301). One that ends a PK (`PK_BATTLE_END`, `PK_BATTLE_ABNORMAL`) ends it, as do ten minutes without any PK message and a reconnect, which cannot tell |

A `gift` tells a viewer's 一轮送礼 by the gifts of each message, and once more as it `ended`, with none: the page makes her
round of those it does not throw at the 捣蛋鬼. Its gifts and a `guard` carry what the 宝箱小游戏 counts, by what the viewer
paid, as the chest does:

| Field | What |
|---|---|
| `gift`'s `faceUrl` | The viewer's face as the message carries it, empty when it has none and as the round `ended` |
| `gift`'s `items` | The viewer's gifts in the message: each its `giftId`, `name` and `price` of one, `spend` in 金瓜子 (a 盲盒's is the box's price, not what it opened), `count`, whether it is `blind` and whether that opened a 浪漫城堡 (`castle`); a 盲盒's id, name and price are those of the gift it opened. Her round's gift priced highest is the first of those of the highest `price`, and how many of it all of its `giftId`: the same rule as Core's 一轮送礼 (`GiftRoundFeature`) |
| `guard`'s `spend` | What the 大航海 cost in 金瓜子, for all its months; a push B站 repeats (the same `Tid`) is told once |

A `blindBoxQuery` tells a viewer's 盲盒查询 as its reply went out, sent or given up (a first rate limit waits for its retry),
for the 账单卡: `uid`, `nickname`, `period` (今日, 本月 or 今年), `result` (`Gain`, `Even`, `Loss`, or `None` with no blind box
recorded) and `spend` and `profit`, the 投入 and the 盈亏 without its sign as the reply writes them (`BlindBoxTally.Shown()`),
null for `None`. It is a C show (#401): it cuts a 日常小动作 or her wave short, but plays over no other show nor blind boxes she
shakes, never queued, never while the 捣蛋鬼 is here; and any gift cuts it short at once, blind boxes and a round's gift that
plays nothing too.

An `entry` tells a viewer coming in: `uid`, `nickname` and `wave`, whether they wear this room's 粉丝团 (`FanClubLevel`).
She waves only at those; anyone else coming in still counts as something happening for 犯困, as a `danmaku` does. Her wave is
a D show, only while she is idle, and anything cuts it short.

A PK is told event by event only while it is 1-on-1: a `PK_INFO`'s `pk_basic.type` 2 (random) or 6 (invited), its `members`
exactly two and this room one of them, sides told apart by `room_id`. Before a `PK_INFO` says so none is told, and in one of
more than two (8) none at all, nor in one not matched (`PK_BATTLE_PRE_NEW`) on this connection, joined part way through after
a reconnect; `pk` above is still told. A message of another PK (its `pk_id`) coming while one goes on, its end never come,
ends that one. A 胶囊 B站 left a part of out is left out, the others told. Times are B站's, each
message's `timestamp` measuring from when it came, so a local clock that is off does not matter (`DesktopPetPk.cs`):

| Event | When | Fields |
|---|---|---|
| `pkMatch` | Once the 4 questions about the other streamer, asked without the login as the match (`PK_BATTLE_PRE_NEW`) came, are all answered or 3 seconds passed; once a PK | `leftMs`: how long, as it is told, until the PK is fought, 10 seconds after the match; `intel`: `name`; `rank`: `{name, stars (0–3), top, place (0 not on 全站排名)}` or null; `firstWin`: true, false or null; `fans`, `guards`: a number or null; `top3`: `[{score, wealth, guard (0 none, 1 总督, 2 提督, 3 舰长), medal (the level of the other streamer's 灯牌 they wear, 0 none)}]`, `[]` unanswered or with a score left out |
| `pkCondition` | Our 4 号胶囊 (`capsules_v2`) the first time it is a condition, as “差10票翻倍” or “差1人翻倍” | `text`: B站's words without `<% %>` |
| `pkChallenge` | Our 5 号胶囊 turning “挑战成功” or “挑战失败”; once a PK | `result`: `Done` or `Failed` |
| `pkDouble` | Our 4 号胶囊 turning “2倍加成中”; once a PK | — |
| `pkCountdown` | 10 seconds before the doubling's `end_time` (`double`, by the first `PK_INFO` telling it that has a `timestamp`), and at `PK_BATTLE_START_NEW`'s `pk_countdown`, 10 seconds before scoring stops (`last`). Known only later, at once with less left; not once that moment passed, nor once the PK ended | `kind`: `double` or `last`; `leftMs`: how long to that moment as it is told |
| `pkScore` | Each `PK_BATTLE_PROCESS_NEW` and `PK_INFO` | `ours`, `theirs`: the votes |
| `pkEnd` | `PK_BATTLE_END` | `ours`, `theirs` |

Each is told once, as it happens: a page whose events reconnect is told none of them again.

A `danmaku` tells only `uid`, `nickname` and `side`, the 站队 it takes: 1, hers, when all of it is "1", -1, the 捣蛋鬼's, when
it is "2", else 0 (Core compares it trimmed, as a 报名抽奖 compares its keyword): what a viewer wrote never reaches the
stream. The account's own danmaku, the bot's thanks,
welcomes and 盲盒播报 coming back from B站, are not told. `summon` is the streamer's 叫它来: the 捣蛋鬼 comes once the show she
plays is over, and the blind boxes she shakes for their 盲盒播报 opened. The page gives itself an id as it loads, asks for its
events with `/desktop-pet/events?page=` and that id, and reports the 捣蛋鬼 setting off, called or on its own, with
`POST /desktop-pet/report?visit=start&page=` and the id, and leaving with `visit=end`, also when it leaves before it set off,
as when a PK starts or the room disconnects; from these Core tells the GUI whether it is on its way or on the page. A page
gone, as the streaming software reloaded it, no longer has it there. Each such report also says `run=`, the `run` of the
state the page was told last: how many times the 桌宠 was turned off. Core takes none from before it was last turned off,
however late it comes, as the page forgot that 来访. The page sends its reports one after another, each once Core has
answered the one before, and one that got no answer, or a 5xx, again a second later until it gets one. Each time its events
reconnect, Core has forgotten the 捣蛋鬼 on it, and the page reports it setting off again with the first state it is told, or,
the one 叫它来 called not yet set off, `visit=called`: it is on its way. A state of another `run` than the page had tells it
the 桌宠 was turned off while its events were down: it forgets all first, as when it is switched off.

## The page

Design source: the desktop pet design package's board `docs/design/desktop-pet/boards/DP-DesktopPet.dc.html`, kept in step
with this page (`DesktopPetBrowserTests` compares the two, show by show, pixel for pixel).
Its engine is `engine.mjs` (which show plays when, the 一轮送礼, the 心情 and 日常小动作, what she and her sprite do at a
moment) and its drawing `pet.mjs` and `effects.mjs`, ported function for function on one Canvas 2D; `page.mjs` hands each
event above to the engine's handler of the same name. The board's numbers measured on her pictures are the current
character's `desktopPet` (`../characters/README.md`); the shows' timings, effects and the sprite's ways stay here, the same for
every character. The page plays every row of the 演出表: the 心情, the 日常小动作 and their mishaps (the 扭蛋 coming up empty is
its mishap: `GACHA`, `gacha`, the cabinet `drawGacha`; the board's `GACHA` parts measured on her pictures, `win`, `bay`,
`knob`, `outlet` and `cell`, and where the plush comes down into her arms, `hug`, are her `points.gacha`, its timeline `t` stays in `GACHA`;
the 火锅's is the chili burning her, the beef picked from the red pot: `HOTPOT`, `hotpot`, `atTable`, the pot's steam `potSteam` and
the chili's `flame`; the board's `HOTPOT` points measured on her pictures, the pot's rim `pot` and where the 豆奶 is handed over
`give`, and the meatball on her chopsticks its `hotpot` has inline, `tip`, are her `points.hotpot`, how far back she kneels, `back`, and its timeline `t` stay in `HOTPOT`; the 手游's is losing, the phone
falling on her face: `MOBILE`, `mobile`, the sofa standing from her `propSpot.sofa`; a cos's is its costume's own: `COS`,
`cosplay` (the board's `cos`), in a costume picked as it starts (`o.costume`), the palm strike's rings `aura`, the fan
flying round her `fanFly`, its flames `fireAt` and the smoke after them `smoke`, the ice pillars `pillars`, the butterflies
`butterflies`, 电竞少女's shots `bolt` and her gun spun, flung up and falling on her head `gunTrick`, 绿袍女武将's light arrow
`arrow`, what she drops, `item`, popping out and picked up by her sprite (`itemSpot`), and its blowing `blowAir`
(`blowSpot`); the board's `COS` numbers measured on her drawings and her sprite's, where its effects burst and its blows
land, where the fan leaves her hand and comes back to it, where a shot leaves the muzzle and an arrow lies in its groove,
where her sprite takes her hand, puts her cap back on and blows, and where what she drops pops from, lands and is handed
back, are her `points.cos.<costume>` (her sprite's lips as it blows, the same in every costume, `points.cos.lips`), its timelines, effects (the ice pillars' places, in her heights from her feet) and her
sprite's ways stay in `COS`; the 直播's is the stream freezing (its own effects `fanFx`, `drawFanFx`: blocks over her
`mosaic`, the buffering wheel `loading`, the 捧场大哥's screenshots `snap`): `LIVE`, `live` (the board's 直播), her ring light, and the nine
捧场大哥, `FANS`, each coming in its own way (`fanWay`) to its seat on one arc over her head (`SEAT_ARC`, `FAN_H` tall), her left
half first, then her right, and doing its own act there (`fanState`, its effects `fanFx`); the fox last, drawn as one that
came before it till it goes poof, that one and she startled to see two of it, by the show's seed; cut short, they fly back the
way they came and the light shrinks away in `LIVE_GO` ms (`letGo`, as the 对手情报卡 rolls up)), entries, gifts, blind boxes,
castles, 大航海, a new first place on the 礼物榜 (found by the 礼物榜页's `../gift-board/changes.mjs`), each step of a lottery,
a 盲盒查询's 账单卡 and, in a PK, the 对手情报卡 her sprite prints (`pkMatch`, `intelShow`, the card `pk-intel.mjs`, the design
package's `lib/pk-intel.js`), her 举牌 (`pkCondition`, `pkDouble`, `pkCountdown`: the double bonus's condition, the double on, a
countdown to the double's end or the PK's; `signShow`, the sign `sign.mjs`, its numbers in 万 as the card writes them), the
双倍挑战 done or run out (`pkChallenge`, `pkChallengeShow`), the 中途比分 (`pkScore`, `PK_GAP`, `pkGapShow`) and the PK's result
(`pkEnd`, `PK_RESULT`, `pkEndShow`); and the 宝箱小游戏 (below). In a PK (the state's `pk`) she does no 日常小动作, as on the board.

Her speech bubbles and the effects' marks are in the 礼物榜页's Noto Sans SC (`../gift-board/fonts/noto-sans-sc.css`, `SANS`
of `../gift-board/paint.mjs`), loaded before she says anything; the stream's PC need not have the board's PingFang SC.

Her drawings at the 火锅's table and on the 手游's sofa (design package README 17) were drawn with the prop and cut out of it:
kneeling she is cut off at the tabletop, and lying the seat's front hides her below it, so away from it she would hang in the
air without legs. Their sheets (her `fixed`) stand every drawing where the standing one in cell 1 does, not on its own centre
and foot, and the prop stands from that spot as it was drawn (`propSpot`, `fromSpot`), so the two meet in every drawing. The
sofa is drawn under her, the table over her, and what of her drawing at the table lies over it (her hand in the pot, her
chopsticks, her bowl) again on it (`redrawHer`). Through the in-betweens of a show that slides her (`st.slide`) she moves up
and down as well as across: she kneels 27 px back behind the table in the frames of kneeling, out of sight under it. A show
that cuts in while she is drawn in a pose that needs a prop (`atProp`, its loop and the in-betweens to or from it too) keeps
the prop as it was, and her where she was at it, for as long as she is: she gets up through the in-betweens from grace, her
bowl, sitting, lying, cheering and holding her nose, and from eating, the chili, the 豆奶 or the phone on her face there is
no way (`noWayThrough`), so the new pose comes in at once and the prop goes with it. Then she goes over to her new place in
`UNPROP` ms. Her sprite spins round where a prop comes up and goes (`spinAt`), and it pops up and shrinks away as the 扭蛋
cabinet does (`popped`, `drawPopped`).

The page is 480 × 640 design px, scaled with the browser source and standing on its bottom edge, and draws her pictures at
their own resolution. It loads her pictures and props at once but for the sheets of the 日常小动作 (the 扭蛋's with her sprite's
carrying the battery and the plush, a cos only its costume's two and her sprite's sheet 6, and the 直播's sheet 41 and the
捧场大哥, `fans`), the castle, 大航海, the lottery and her PK sign, each with its strips and the in-betweens
into it from a pose she always has (`tweenSheet`) when it first plays (the lottery's too when she first waits through one,
and with a PK's other shows, which have poses of it), and the 宝箱小游戏's, hers and the 捣蛋鬼's, when it is first to come: all of them decoded take about 584 MB, the 扭蛋's 110 MB more, the 火锅's and
the 手游's 147 MB, a cos costume's about 12 MB and its in-betweens (all seven 84 MB) and the game's more. Her sprite's sheet of the 火锅 (`sp5`) loads with the page all the same: its chewing is
one of the sprite's moving drawings, which are measured on their cells as the page loads. A pose whose sheet is still loading keeps her in the drawing she has, her sign waits for its sheet to fly, and through a
扭蛋, a 火锅, a 手游, a cos or a 直播 she stands as she was until its sheets are there. A load that fails, as when the web service restarts, is tried again when
next asked for, at the soonest a second later: the game's while it is still to come, a sheet's when its show next plays.

## The 宝箱小游戏

The design package's README 12 and its board with `game` 开 are the game; the page plays it as the board does, its engine in
`engine.mjs` (the 来访's clock, `gameUpdate`, where everything is at a moment, `gameState`, and the tug bar's rules, from
`gameGift` on) and its drawing in `pet.mjs` (`drawGame`, the tug's board `drawBoard`, a 绝杀 `drawBuzzer`). Nothing of it is
drawn while the 捣蛋鬼 is away, and her shows are as they were.

The 捣蛋鬼's drawings, its loops and in-betweens, and the chest's are the same for every character, in `prankster/`; its
`prankster.json`:

| Field | What |
|---|---|
| `anchor` | How tall the standing drawing the chest was drawn beside is, in the chest's px |
| `sheets`, `poses`, `strips`, `transitions`, `frames` | Its pose sheets (3 × 2, the first cell its idle drawing, the ruler), its poses' `[sheet, cell]`, its loops and its in-betweens, as a character's |
| `cuts` | Its changes of pose left a plain switch on purpose, either way round (its disguises pop on and off, it ducks out of sight, falls, tumbles); knocked flying and turning round it always switches, and any other change with no in-betweens of its own goes by way of pulling its rope (`pkRoute`) |
| `props` | The chest, shut and open, the ring picture each of its two handles is, and the paper ball a danmaku throws |
| `ring` | In the chest's px: the link a ring hangs from, in from the chest's side and up from its foot; the point of the ring's picture it hangs from; from there to the middle of its band on the far side |
| `lid` | Where her sprite takes hold of the open lid to pull with her, in from the chest's side and up from its foot |

The 直播's 捧场大哥 are the room's too, the same for every character, in `fans/`; `fans.json` has each one's drawings by its
key in `FANS` as `prankster.json` has the 捣蛋鬼's (`sheets`, `poses`, `transitions`, `frames`, and `cuts`: it turns to face the
viewer once at its seat, the fox's own drawing comes in at its poof, `disguise>reveal`, where it was drawn as another). Each
one's first cell is its idle drawing, the ruler; a change of its pose plays its in-betweens either way round (`drawFan`).

Her chest at home, 连守 and what the 捣蛋鬼 remembers (who hit it last, whether it got away with the chest) live in the page
alone: they start from nothing in a room and are gone when it disconnects, the page reloads or the 桌宠 is switched off. Amounts
come from Core in 金瓜子 and are counted in 电池, as the board says them.

The page's checks against the board, for whoever changes it or her pictures. The design package's `tools/server.mjs` serves
the page beside the board, as the web service serves it, telling it it is on in a connected room with the default settings:
`node docs/design/desktop-pet/tools/server.mjs 8820`.

- `DesktopPetCharacters.test.mjs` (`node --test`) finds every change of pose in her shows (a cos in each costume) with no way across, and on the
  宝箱小游戏's routes every change of hers with none and of the 捣蛋鬼's with neither in-betweens nor a cut written down, every
  change of a 捧场大哥's in a 直播 (40 seeds, as the design package's `tools/check-board.mjs` plays them) with neither, and
  any picture `prankster.json` or `fans.json` names that is not there. `DesktopPetGame.test.mjs` checks when the 捣蛋鬼 comes and goes, the
  tug bar's rules (the sides, 秒杀, time-up and 绝杀, what danmaku do), what scares it off and what goes into her chest.
- `scripts/desktop-pet/compare.mjs --port 8820` plays every show, 心情 and round, and the 宝箱小游戏's routes of the design
  package's `tools/check-game.mjs` (played on the page by `scripts/desktop-pet/routes.mjs`), on the page and the board from one
  seed, frame by frame on one clock, on Chrome's CPU canvas, and compares their pixels. `DesktopPetBrowserTests` runs it, about a minute, when
  `AETHER_TEST_CHROME` is set.
- `node docs/design/desktop-pet/tools/motion-scan.mjs 8820 --page` finds the sprite moving more than 20 px in a frame. It plays
  every show (a cos in each costume) in real time, about eleven minutes, too long for a test: run it after changing the sprite's flight, its circling, a toss or
  the pace of a round.
- `node docs/design/desktop-pet/tools/play.mjs <show[:variant]> <ms,…> <out.png> --page [--line]` grabs the page at moments
  of a 试演 playing in real time, a cos in the costume after a slash (`cosplay/fighter:Mishap`).

## Deliberate differences from the board

- Core tells the page what happens, so the board's buttons, scenes, caption, fast-forward, stand-in stream behind the page and
  stand-in 盲盒播报 are gone. A 一轮送礼 is Core's: one for each viewer, several at once, over when Core says, and its blind boxes
  open when their result comes. The board kept one round and ended it on its own timers. One 盲盒播报 reports every box the
  viewer sent before it went out, over however many rounds, and none sent while it went out: its result opens that many of
  the viewer's boxes, oldest first, and the rest are shaken on until their own.
- A gift message, and a 大航海, counts once for 开心. The board counted a round's gifts as they came and its show again when
  it started, so two gifts in a minute made her happy.
- A PK countdown counts to the moment Core told, `pkCountdown`'s `leftMs` after the page was told, on its clock (Core has it
  from B站's server time); the board's buttons counted 10 s from when they were pressed, and its 整场 PK played B站's moments on
  its own clock. Neither the buttons nor the 整场 PK are on the page. A 试演 of a countdown counts from 10, and cut short it is
  over, as any 试演, not held up again.
- The 对手情报卡 starts as Core's `pkMatch` comes, once the other streamer is looked up (up to 3 s after the match), and is
  rolled up as the PK starts, as the board's, cut that much shorter, and more for a show it waited behind or her waking up
  first (none once the PK has started); the board's started at the match. A countdown she wakes up for ends as soon after
  its 0 as any. Each `pkScore` is weighed against the one before, and the 20 s between
  two 中途比分 are on the page's clock, from the last that played; the board's 整场 PK counted them on its PK's clock. A new PK
  (the state's `pk` turning true) stands at 0 : 0 with none of the 20 s left, as the board's 「PK 开始」.
- She does no 日常小动作 while she shakes a round's blind boxes. Waiting for the 盲盒播报 takes up to half a minute; the board's
  stand-in took 0.8 s and a 日常小动作 could start in it.
- The thresholds, the minutes before each 心情 (0 never), the 日常小动作's interval, which of them she does and their chance of a
  mishap, the shows turned off and her lines are the state's; the board's are fixed. Without a room she stays calm, and her
  quiet-room clocks start when one connects.
- A castle in a 一轮送礼 stops its gift and blind box shows and waits for its blind boxes' result as they do, and every castle
  opened plays, one after another, as many as the result says (`castles`, boxes the page never saw too): B站 gives a castle
  only out of a 盲盒, so a castle sent as a gift is that gift. The board also played a castle sent directly, and a blind box
  show after it in the same round.
- The lottery is Core's state, so its steps play as its phase changes and she waits through it by that phase (entries open, a
  draw coming), not by the steps the board's buttons started: a 试演 of a step leaves her as she was. She reacts to a draw at
  its DrawUntil, when the 抽奖页's effects end; its show, which holds her breath 2.5 s first, starts that much earlier. A pool
  lottery has no end of its own, so it ends as a new lottery replaces it, and between draws she does her 日常小动作. The viewer a
  pool calls is named by UID, all its state has, as the 抽奖页 names a winner without a nickname.
- A new first place on the 礼物榜 is crowned after the show of the 一轮送礼 that took it, its blind boxes' once the 盲盒播报 opens
  them; the board's gift said it took first place. The 礼物榜 reaches the page another way than that gift and may come first:
  the crown then waits for the gift's round. As on the board, a 大航海 is not crowned.
- A 试演 starts its show at once, or holds her in its 心情, until it is stopped; stopping it never stops a show of what happened.
  A show's 试演 played out, or cut short by a show of what happened, is reported with `POST /desktop-pet/report?trial=` and the
  number Core told it with, as the video page reports what it played, and the GUI offers another; a page reporting one after
  the next started ends nothing, and a 试演 whose pages all went away (the streaming software reloaded it) is over too.
- Shows, 心情, 日常小动作, endings, lottery steps and kinds of lines go by their ids in the 演出表 rather than the board's Chinese
  names, and her lines are picked with `Math.random`, not the board's fixed seed.
- A cos picks its costume as it starts, a 试演's too, by the same draw as the board's after which daily and whether it goes
  wrong; the board has a button for each costume, and played without one it took the first.
- The 宝箱小游戏 comes on its own every `pranksterMinutes`, counted from the room connecting, never at 0, and at most twice an
  hour, or when the streamer 叫它来; the board's game was on or off and came every 30 minutes. It sets off once its pictures
  are there and only in a connected room: one due when the room disconnects does not come, and one here runs off as at a PK,
  its 来访 counting for nothing, what was thrown or kept aside for her chest too. The page reports it setting off and leaving.
  What it and she say in a 来访 are her character's lines of the groups `chestGame` and `prankster` (a space breaks the
  捣蛋鬼's line), and a paper ball is a 幸运纸团 `luckyPercent` times in a hundred, never at 0; the board said fixed lines,
  and three balls in ten were lucky.
- The viewers of a 来访 are the room's. Whoever sends a 人气票 or 小花花 is on its side with the face their gift message
  carried, or, with none, the first character of their name on the side's colour; the board's are eight sample viewers with
  avatars of their own. A gift message's gifts are each taken as the board takes one, so one message may throw some and keep
  others for her 一轮送礼. The page lets the faces go when the 来访 is over, but for one a 绝杀 still shows; the board keeps its
  eight. The 站队 a danmaku takes is Core's to tell, and a viewer B站 tells with no UID takes
  none and is not called out (flying over, any danmaku still freezes the 捣蛋鬼); the board's buttons say 1 or 2 for one of
  its viewers.
- Any other gift is kept aside for her chest, playing nothing, until its viewer's 一轮送礼 comes to the 中礼物 threshold, when
  its show plays and scares the 捣蛋鬼 off. As on the board the whole round counts, what it sent before the 来访 too, and
  no 人气票 or 小花花 thrown in it; the round is Core's, one for each viewer, where the board has one for all. A viewer's
  blind boxes sent while it is here wait, unshaken, for Core's 盲盒播报: one that cost less than a 中礼物 in all plays nothing
  while it is here, a bigger one, or a castle, plays and scares it off. The board's stood in for the 盲盒播报 3.8 s after
  the round's last gift.
- A first place taken while it is here is crowned once it has gone and the chest is home. Taken by a gift whose own show
  scares it off (a round come to a 中礼物), the board crowns it right after that show, before the shows that waited; the
  page, told of it while the 捣蛋鬼 is still here, crowns it as any other taken then, after them (`gm.top`). The 礼物榜 tells
  the page of it apart from the gift, before it or after, where the board's gift said so itself.
- A 试演 and a show turned off scare it off too: a gift's show turned off sends its ring of light all the same and plays
  nothing, and a 试演 scares it at once, with no light and no name rising from the bar. A PK does as the board's button
  did, and a lottery is drawn, keeping it away, by `lotOf` whether its show is on or not.
- While a 来访 is wound up a show of what happened waits its turn, as on the board; a 试演 starts at once all the same, and
  then waits for the chest to be home and her hair to be smooth, whatever it takes over: a show that scared the 捣蛋鬼 off and
  waits, 守住了 or 被偷了 before the sprite has patted her hair smooth, or none (a PK scared it off). Taking over one of the
  game's own shows she waits in the pose she had there, cheering on after 守住了 and 打飞 and kneeling after 被偷了, and says
  on its line until that show would have stopped it; otherwise she waits standing, or cheering frizzed after the lightning.
  Her hair is patted smooth before she shakes a round's blind boxes too, and the 捣蛋鬼 comes again only once the last 来访 is
  tidied up.
