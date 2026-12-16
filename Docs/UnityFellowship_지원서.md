# Unity Fellowship 지원서 초안 (2026-12-16)

> 마감: 2026-12-18 17:00 ET = **한국 시간 2026-12-19(토) 07:00**. 지원서는 영어로 써야 한다.
> 지원 사이트 unity.grantplatform.com 은 로그인해야 실제 입력 칸을 볼 수 있다. 아래는 공식 FAQ와 약관(4.3)에 나온 항목 기준 초안이다. 칸 이름과 글자 수 제한이 보이면 거기에 맞춰 줄인다.
> **[확인]** 표시는 사용자가 정해야 하는 값이다(제 임시 값).

## 0. 내가 정해야 할 것

| 항목 | 임시 값 | 이유 |
| --- | --- | --- |
| 출시 형태·시기 | Steam 얼리 액세스, **2027년 11월**(확정 2026-12-16, 지원서 출시일 칸 2027-11-30) | "2027년 3월 기준 약 1년 뒤 출시" + 약관 "2028-03-01 전 출시" 조건 |
| 데모 | 2027년 6월 Steam 넥스트 페스트 전후 | 홍보 순서(페이지 → 데모 → 크리에이터) |
| 가격 | 9.99달러 | 친구 협동 병맛 장르의 일반적인 가격대 |
| 지원금 사용 비율 | 아래 4절 | 아트가 가장 약하므로 가장 큰 몫 |
| 팀 | 1인(ENZEUN) + 외주 | 사실 그대로 |
| 다른 지원·퍼블리셔 | 없음 | 사실이면 그대로 |

## 1. Project description (게임 소개)

**One-liner**
> 4 friends. 4 spoons. 1 building-sized boss.

**Description**
> Spoon Slayer is a first-person online co-op boss raid for 1–4 players, where everyone is armed with nothing but a spoon.
>
> The boss is huge, serious, and terrifying. You are tiny and holding cutlery. Each hit does almost nothing, so the team has to hit it thousands of times. Hold left click to keep spooning, or mash it to go faster. When the boss's leg flashes, right-click to parry. Successful parries build up the boss's groggy gauge, and when it is full the boss falls to its knees and everyone rushes in to hit its head. Miss the parry, and you ragdoll across the map — and the whole team sees your name on screen as the reason the attempt failed.
>
> That contrast is the core of the game: the boss never jokes, but the players can't stop laughing. Friends fly into each other, revive each other by hitting their ragdolls with a spoon, and argue over who missed the parry. At the end of each fight, the results screen awards titles like "Today's Culprit".
>
> Between fights, players spend rewards on a skill tree: faster auto-attack, more damage, a longer spoon, bigger groggy gain. As they upgrade, the spoon changes from dirt to bronze, iron, silver, gold and finally a dragon spoon. There are three difficulties: Casual, Hard, and "Korean" (one hit and you're down).

**Why this game (시장)**
> Friend-group co-op comedy games are one of the fastest-growing spaces in indie games. Spoon Slayer's hook can be understood from a single screenshot or a 10-second clip: a tiny spoon against a giant boss, and a friend flying through the sky. The structure also suits a small team: after launch, each new boss adds a new fight without needing new systems.

## 2. Development stage (현재 개발 단계)

> Spoon Slayer is a playable online prototype built in Unity 6 over the past week of full-time development, on top of earlier design work.
>
> **Working now:**
> - 1–4 player online co-op over Steam P2P (Netcode for GameObjects + Facepunch Transport), host-authoritative, with lobby and invites
> - Core combat loop: hold-or-mash attacks, parry timing, groggy gauge, ragdoll knockback, revive-by-hitting
> - 5 bosses (four giant variants and a two-phase red dragon) plus an experimental "weak-point herding" boss
> - 53-node skill tree with persistent progression, spoon material tiers, and 3 difficulty levels
> - Results screen with personal stats and "Today's Culprit" awards
> - Korean/English localization, settings, sound and music
>
> **Playtesting:** The first playtest with friends (3 players) was positive: both testers said it was fun and gave six concrete pieces of feedback, all of which went into the next build (groggy gauge, jump dodges, tighter parry windows, a harder difficulty). A second playtest is planned this week.
>
> **What is still rough:** Most art is placeholder (primitive shapes, a box-built dragon, store assets). The core loop is being finalized through playtests before content production starts.

## 3. Release and commercial plan (출시·사업 계획)

> - **Platform:** PC (Steam), online co-op 1–4 players
> - **Steam page:** Q1 2027, followed by short clips on X/TikTok/YouTube Shorts to build wishlists
> - **Public demo:** mid-2027, aiming for Steam Next Fest
> - **Early Access launch:** November 2027, priced around $9.99 **[확인]**
> - **During Early Access:** new bosses as content updates, using a boss framework that already separates "boss body" (model and animation) from "patterns" (logic and networking)
> - **Marketing:** The game is built to be clipped. I also have experience running a horror-game YouTube channel, which gives me a direct way to make and distribute gameplay video, and the plan is to reach streamers and creators once the demo is out.

## 4. Development plan and use of funds (지원금 사용 계획)

> The biggest gap between the prototype and a commercial release is art, and the biggest risk for a solo developer is time. Design, code and online multiplayer are already in place, so the grant goes to an artist, to my own full-time focus, and to getting the game seen.

| Area | Amount (USD) | What it pays for |
| --- | --- | --- |
| Contract 3D artist | 18,000 | Boss and character models, rigging and animation in one consistent style (incl. the dragon and player hands) |
| Developer time | 10,000 | Full-time focus on the game through launch (makes the Nov 2027 date realistic) |
| Player, UI & environment art | 5,000 | Spoon tiers, arenas, menus, Steam capsule art |
| Marketing | 6,000 | Trailer editing, festival submissions, creator outreach |
| Hardware & tools | 4,000 | Dev PC upgrade, test hardware for 4-player sessions, tools/licenses, Steam fee |
| Audio | 4,000 | Original music and key sound effects (hits, parry, boss) |
| Playtesting & localization | 3,000 | External playtest sessions, localization beyond Korean/English (e.g. Japanese, Chinese) |
| **Total** | **50,000** | |

결정(2026-12-16): 보스 에셋 외주 22,000 → 계약직 3D 아티스트 18,000, 본인 개발 시간 10,000 추가, 개발 PC는 장비·도구에 포함. 지원서 글과 피치 PDF에 반영함.
- 약관 5.2조: 지원금은 "개발과 출시에만", 예시는 팀·외주 비용, 도구·서비스, 테스트, 마케팅. 개발 PC·본인 인건비는 명시 없음 → 선정 후 지원금 계약서(비공개)에서 확인. 허용 밖 사용은 환수될 수 있음.
- 한 번에 지급, 마일스톤 없음. 미국 원천징수 최대 30%(조세조약으로 줄 수 있음), 송금 수수료는 본인 부담.

## 5. Roadmap to launch (출시까지 로드맵)

| When | Milestone |
| --- | --- |
| Dec 2026 – Jan 2027 | Second playtest round, lock the core loop |
| Q1 2027 | Steam page, first gameplay clips, art direction and outsourcing begin |
| Q2 2027 | First boss with final art, vertical slice, external playtests with strangers |
| Mid 2027 | Public demo (Steam Next Fest) |
| Q3 2027 | Remaining launch bosses, balance, polish, localization, using demo feedback |
| Nov 2027 | Steam Early Access launch |

## 6. Team (팀 소개)

> I'm a solo developer from South Korea working under the name ENZEUN. I worked for almost four years (2019–2023) as a gameplay developer at a game startup, then ran a horror-game YouTube channel, and I'm now building games in Unity. On Spoon Slayer I do design, programming and networking myself, and I use store assets, AI tools and contractors for art and audio. I own or hold the rights to every asset in the game.

**[확인]** 회사 경력은 Unreal(Blueprint)이었다. 굳이 쓰지 않아도 되지만, 물어보면 사실대로 답한다.

## 7. Fellowship goals (펠로우십에서 원하는 것)

> As a solo developer, my biggest risks are art quality and visibility, not engineering. The grant would let me hire artists for the bosses that sell the game's hook. From the Fellowship's support, I'd most value:
> - feedback on game design and the commercial pitch from experienced developers
> - multiplayer/netcode office hours (Netcode for GameObjects at scale, Steam P2P)
> - marketing support around the Steam page, demo and launch
> - introductions to publishers or partners for console versions after launch

## 8. Other funding / publisher (다른 자금·퍼블리셔)

> None. Spoon Slayer is self-funded, with no publisher and no other grants.

---

## 영상 구성안 — 싱글플레이 녹화 (1분~1분 20초, 영어 자막)

> 결정(2026-12-16): **혼자 녹화**. 영상은 YouTube 일부 공개로 올림: https://youtu.be/TXwDEl20P5c (1:02, "Spoon Slayer [DEMO] _ Play Video"). 빌드 zip은 Google Drive 폴더 `SpoonSlayer_UnityFellowship2027`(링크 공개·뷰어, 로그인 없이 열리는 것 확인): https://drive.google.com/drive/folders/13nFREgiM8C7-fyAKZaFd4tszklMZ737z?usp=sharing — 지원서 Video·Build 칸에 넣고 저장함.
> FAQ: "what your game is, how it feels". 다듬지 않아도 된다. OBS 또는 Win+G, 1080p.
> 녹화 전에 첫 화면 Language → English. 진행도는 강화가 좀 된 상태가 보기 좋다(재질 변화·자동 공격이 보임). 데미지 숫자가 잘 보이게 보스 발에 붙어서 찍는다.
> 혼자서는 못 보여 주는 것: 숟가락으로 친구 부활, 래그돌 볼링, 다른 사람 이름이 뜨는 범인 표시. → 자막으로 "협동 게임"임을 분명히 말한다.

| 시간 | 화면 | 자막 |
| --- | --- | --- |
| 0:00–0:05 | 보스 발밑에서 위로 올려다보기, 숟가락 든 손 | "One spoon." |
| 0:05–0:09 | 뒤로 물러나 보스 전체가 보이게 | "One building-sized boss." |
| 0:09–0:20 | 발밑에서 누르고 있다가 연타로 바꾸기, 데미지 숫자, 타수가 올라감 | "Every hit does almost nothing. So hit it thousands of times." |
| 0:20–0:30 | 다리가 번쩍임 → 우클릭 패링 성공 | "When it flashes, parry." |
| 0:30–0:38 | 일부러 패링 실패 → 래그돌로 날아감 | "Miss, and you go flying." |
| 0:38–0:48 | 그로기 → 보스가 무릎 꿇음 → 머리를 마구 때리기 | "Parry enough and it falls to its knees." |
| 0:48–0:56 | 대기실 스킬 트리, 숟가락 재질 | "Upgrade your spoon between fights." |
| 0:56–1:06 | 드래곤 비행·브레스 (깨기 어려우면 거인 보스 격노로 대체) | "5 bosses in the prototype." |
| 1:06–1:14 | 보스 쓰러짐 → 결과 화면 | "Shown solo. Built for 2–4 friends — with online co-op." |
| 1:14–1:20 | 타이틀 | "Spoon Slayer" |

- 자막은 영상 편집기에서 넣는다(Clipchamp 같은 무료 편집기로 충분). 편집이 부담되면 자막 없이 올려도 된다 — 게임 UI가 영어이고, 지원서 본문이 설명을 대신한다.
- **Google Drive 제출**
  1. 영상 파일(mp4)과 빌드 zip(`Builds/SpoonSlayer_Proto_2026-12-16.zip`, 89MB)을 드라이브 폴더 하나에 올린다.
  2. 폴더(또는 파일마다) 공유 → 일반 액세스 "**링크가 있는 모든 사용자**", 역할 "**뷰어**".
  3. 로그아웃한 창(시크릿 창)에서 링크를 열어 재생·다운로드가 되는지 확인한다. 영상은 업로드 직후 "처리 중"일 수 있으니 미리 올린다.
  4. 지원서의 Video 칸에는 영상 파일 링크, Build 칸에는 zip 링크(또는 폴더 링크)를 넣는다. 웹사이트 칸이 필수면 같은 폴더 링크를 넣는다.
- 빌드 링크 옆 안내: 첫 화면 "Play Solo"로 바로 시작, 좌클릭 누르기·연타 = 공격, 우클릭 = 패링(다리가 번쩍일 때), ESC = 메뉴. (지원서 Build details 칸에 이미 적었다.)
