# 시그널 헌터 전용 에셋 출처

「들어라! AR 시그널 헌터」에만 쓰는 외부 에셋의 원본과 출처 기록이다. 두더지 게임의 에셋 기록(`ModelSources/README.md`)과 분리해 관리한다.

- 원본 압축·음원: `Downloads/`. Git에는 올리지 않는다(`.gitignore`). 필요하면 아래 표의 출처 주소에서 다시 받는다.
- 원본을 게임용 파일로 바꾸는 스크립트: `Tools/`
- 게임에 넣은 파일: `Assets/_Project/Games/SignalHunter/` 아래 전용 폴더
- 허용 라이선스: **CC0**(조건 없음), **CC BY**(출처 표기). CC BY-SA·NC·ND는 쓰지 않는다.
- CC BY 에셋을 쓰면 아래 표와 게임 설정 화면의 출처 영역에 제작자·제목·라이선스·수정 여부를 함께 적는다.

## 지금 게임에 쓰는 에셋

### 2026-11-23 교체분 (출처 표기형 도트 아이콘·UI)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `itch_shikashi-fantasy-icons-v2.zip` | Shikashi's Fantasy Icons Pack v2 | Matt Firth (shikashipx). 도안 일부는 game-icons.net 기반 | https://shikashipx.itch.io/shikashis-fantasy-icons-pack | **CC BY 4.0** | 2.00 MB | `Presentation/SignalIcons/` 59장: 메뉴와 버튼 9장, 보상 3장, 골드와 잠금 2장, 구슬 3장, 재료 11장, 소모품 2장, 방어구 4장, 무기 2장, 빈 장비 칸 2장, 마법별 `spell_<id>` 21장. 투명 배경 시트에서 32×32 칸을 잘랐고, 어느 칸이 어느 아이콘인지는 `Tools/build_images.ps1`의 표에 있다(같은 칸을 두 번 쓰면 멈춘다). **색을 바꾼 것 1장**: 다 쓴 구슬 `charge_empty`는 AP 구슬의 색을 뺀 것이다. 잠금은 팩에 자물쇠가 없어 열쇠 그림을 쓴다. 모양은 고치지 않았다 |
| `itch_crusenho-complete-ui-essential-free.7z` | Complete UI Essential Pack (무료판, Flat 테마) | Crusenho Agus Hennihuno | https://crusenho.itch.io/complete-ui-essential-pack | **CC BY 4.0** | 0.04 MB | `Presentation/SignalUI/` 8장(panel·panel_dark·button·card·slot·banner·tab_on·tab_off). Frame01a·Button02a_1·Button01a_1·FrameSlot01a·Banner01a·FrameMarker01a의 **색을 나무·양피지·붉은 리본 색으로 바꾸고 2배로 확대**함. 버튼 두 장은 위쪽 빈 4픽셀을 잘라 냄 |

### 2026-11-29 교체분 (아이콘)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `oga_7soul1-496-rpg-icons.zip` | 496 pixel art icons for medieval/fantasy RPG | Henrique Lazarini (7Soul1). 묶음 게시: gnola14 | https://opengameart.org/node/39455 | CC0 | 1.47 MB | `Presentation/SignalIcons/` 13장: 속성 6장, 옷 3장(`leaf_tunic`·`ember_tunic`·`frost_coat`), 지팡이 4장(`leaf_wand`·`ember_wand`·`frost_wand`·`spark_wand`). 낱장 파일 496개 중에서 골랐고, 어느 파일이 어느 아이콘인지는 `Tools/build_soul_icons.ps1`의 표에 있다(같은 그림을 같은 색으로 두 번 쓰면 멈춘다). **색을 입힌 것 2장**: 버섯 갓 옷에 `7FD060`, 서리 외투에 `A8DCFF`를 곱했다. 원본이 34×34라 **32×32 창으로 잘랐다**: 그림이 가장 많이 남는 창을 고르며, 가장자리가 장당 0~10픽셀 잘린다. 모양은 고치지 않았다 |

2026-11-29에 "웬만하면 다 이 팩으로"라는 요청으로 아이콘 72장을 이 팩 하나로 맞췄다. 2026-12-04에 "기존 버전으로 돌리고 중복 이미지만 새 것으로"라는 요청으로 Shikashi 팩 그림을 되돌리고, Shikashi 팩에서 한 그림을 색만 달리해 여러 곳에 쓰던 13장만 이 팩 그림으로 남겼다: 속성 6장(리본 두루마리 한 그림), 옷 3장(튜닉 한 그림), 지팡이 4장(지팡이 한 그림). 구슬 세 장은 한 게이지의 세 상태라 한 구슬의 색만 다른 채로 Shikashi 팩 그림을 쓴다. 이름과 꼭 맞는 그림이 없는 자리는 가까운 것을 썼다: 버섯 갓 옷은 초록 옷, 불 지팡이는 횃불.

공용 화면의 선 아이콘 가운데 이름표가 함께 붙는 가방·망치·재시도만 스킨이 도트 그림으로 바꿔 그린다(`SignalSkin`의 `DrawIcon`). 손전등·장애물·센서·시간·퀘스트는 탐험 중 한눈에 읽히도록 선 아이콘 그대로 둔다. 아이콘은 스프라이트로 임포트해 재료·아이템·제작법·장비 칸·마법 자산의 `icon` 칸에 연결한다(`Tools/Setup/ApplyIcons.cs`). 화면은 그 칸을 그리고, 비어 있으면 파일 이름으로 찾는다.

### 2026-11-23 추가분 (글꼴·배경)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `github_mulmaru-v1.0.zip` | 물마루 (Mulmaru) v1.0 | Mushsooni | https://github.com/mushsooni/mulmaru | **SIL OFL 1.1** | 0.61 MB | `Presentation/SignalFonts/Mulmaru.ttf`(수정 없음)와 라이선스 원문 `Mulmaru-LICENSE.txt`. 시그널 헌터의 모든 글씨(메뉴·헌팅 HUD)에 쓴다. 12px 도트 글꼴이라 화면에서 12px의 정수배 크기로만 그린다(`CozyGui.UseTypeface`). 두더지 게임은 메이플스토리체 그대로 |
| `oga_craftpix-simple-nature-pixel-background.zip` | Simple Nature Pixel Background for Video Game | CraftPix.net 2D Game Assets | https://opengameart.org/content/simple-nature-pixel-background-for-video-game | **OGA-BY 3.0** (출처 표기 필수. CC BY 3.0에서 DRM 금지 조항만 뺀 라이선스) | 0.44 MB | `Presentation/SignalUI/backdrop.png`. 576×324 레이어 4장의 **왼쪽 384열을 잘라 384×640 세로 화면 아래쪽에 겹치고, 위쪽은 하늘색으로 채운 뒤 구름 띠를 한 번 더 넣음**(`Tools/build_backdrop.ps1`) |

OGA-BY 3.0은 이 프로젝트의 허용 목록(CC0·CC BY)에 이름이 없지만 조건이 출처 표기뿐이라 CC BY와 같은 방식으로 다룬다.

### 직접 그린 그림 (외부 에셋 아님)

`Presentation/SignalIcons/`의 5장은 팩에 맞는 그림이 없어 `Tools/build_pixel_art.py`가 문자 지도로 그린다. 외부 원본이 없으므로 출처 표기 대상이 아니다.

| 그림 | 파일 | 그린 방식 |
|---|---|---|
| 가위바위보 손 3장, 유인 방울, 레벨업 트로피 | `sign_rock`·`sign_scissors`·`sign_paper`·`lure_bell`·`level_trophy` | 16×16 문자 지도를 2배로 씀(2026-11-26) |

2026-11-26에 가위바위보 손 도트를 찾아봤지만 CC0·CC BY로 쓸 수 있는 것이 없었다: OpenGameArt의 looneybits 아이콘은 CC0이지만 벡터 그림이고, LPC 손 시트는 CC BY-SA, itch.io의 AllanPatrickCo 팩은 내려받을 수 없는 포트폴리오였다. 7Soul1 팩에도 손 모양·방울은 없다. 2026-11-29에는 속성·주문·재료·장비 32장과 자물쇠도 이 방식으로 그렸지만 밋밋하다는 피드백으로 팩 그림으로 바꿨고, 지금은 한 장도 남아 있지 않다. 모양을 고치려면 스크립트의 문자 지도를 고치고 다시 실행한다. 둘째 인자를 주면 확대한 미리보기 한 장을 함께 쓴다.

```powershell
python Tools\build_pixel_art.py ..\..\Assets\_Project\Games\SignalHunter\Presentation\SignalIcons
```

효과음은 직접 들어 보고 고른 것이 아니라 파일 이름과 길이·음높이 변화를 보고 골랐다. 어울리지 않는 소리는 같은 팩 안의 다른 파일로 바꾼다.

### 2026-11-24 추가분 (몬스터 모델)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `sketchfab_moped-crazy-critter-crate-madcap.zip` | Crazy Critter Crate - Madcap | Moped | https://sketchfab.com/3d-models/crazy-critter-crate-madcap-3cd16b9c97ab4e6cae0cec9a19f1223b | **CC BY 4.0** | 3.75 MB | `Models/Monsters/Madcap/` → 버럭버섯(`grass_mole`, 바람 속성). 대기 Idle, 공격 Attack 1 (headbutt) |
| `sketchfab_moped-crazy-critter-crate-swinecone.zip` | Crazy Critter Crate - Swinecone | Moped | https://sketchfab.com/3d-models/crazy-critter-crate-swinecone-bae685e5a9d9442a85e78b1525b08aaf | **CC BY 4.0** | 2.67 MB | `Models/Monsters/Swinecone/` → 솔방울돼지(`frost_mole`, 얼음 속성). 대기 Idle1, 공격 Attack2 (tusks) |
| `sketchfab_moped-crazy-critter-crate-deadweight.zip` | Crazy Critter Crate - Deadweight | Moped | https://sketchfab.com/3d-models/crazy-critter-crate-deadweight-76e9f7d708ee4ad294428eaf7d0bee75 | **CC BY 4.0** | 4.83 MB | `Models/Monsters/Deadweight/` → 허수까마귀(`spark_mole`, 번개 속성). 대기 Idle (sit), 공격 Attack2 (lash). 전투 높이만 0.65 |
| `sketchfab_moped-crazy-critter-crate-rosehips.zip` | Crazy Critter Crate - Rosehips | Moped | https://sketchfab.com/3d-models/crazy-critter-crate-rosehips-77105716f97341cebfe32f07ce6a18e3 | **CC BY 4.0** | 3.61 MB | `Models/Monsters/Rosehips/` → 주먹찔레(`ember_mole`, 불 속성). 대기 Idle, 공격 Attack1 (punch + slam) |

네 모델 모두 Sketchfab에 로그인해 원본 형식(FBX와 텍스처 JPG)으로 받았다. 압축 안의 `source/Sketchfab_<이름>.fbx`와 `textures/tex_<이름>.jpg`(Rosehips만 `tex_Rosehip.jpg`)를 `<이름>.fbx`·`<이름>.jpg`로 이름만 바꿔 넣었고 모델·텍스처는 고치지 않았다. 프리팹을 만들 때 **전시용 바닥(`mdl_Ground_Mesh`)만 뺐다**. 재질·애니메이터·프리팹과 몬스터별 몰이·전투·초상화 설정은 `Tools/Setup/ApplyCritter.cs`가 만든다(크기와 높이는 대기 동작의 자세를 재서 정한다). 대지 속성 두더지는 예전 모델 그대로다. 네 몬스터의 이름과 도감 설명은 모델에 맞춰 새로 지었고, 저장 데이터와 맞추기 위해 ID는 `*_mole` 그대로 둔다.

### 2026-11-25 교체·추가분 (음악)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `oga_apple-cider.ogg` | Apple Cider | Zane Little Music | https://opengameart.org/content/apple-cider | CC0 | 3.09 MB | `Presentation/SignalAudio/music_menu.ogg` 메뉴 음악. 파일 이름만 바꿨다(Vorbis 스트리밍으로 임포트). 도트풍 화면에 맞춰 칩튠으로 바꿨다 |
| `oga_juhani-junkala-chiptune-adventures-ogg.zip` | 4 Chiptunes (Adventure) | Juhani Junkala (SubspaceAudio) | https://opengameart.org/content/4-chiptunes-adventure | CC0 | 7.73 MB | 네 곡 모두 사용: `Presentation/SignalAudio/music_battle_1`~`_4.ogg`(Stage 1·Stage 2·Boss Fight·Stage Select 순서). 잡은 몬스터와의 전투 음악. 파일 이름만 바꿨다 |
| `oga_great-boss.ogg` | Great Boss | Spring Spring | https://opengameart.org/content/great-boss | CC0 | 2.57 MB | `Presentation/SignalAudio/music_boss_1.ogg` 보스전 음악. 파일 이름만 바꿨다 |
| `oga_8-bit-danger-strong-boss.mp3` | 8-bit Danger!! Strong Boss | HydroGene | https://opengameart.org/content/8-bit-danger-strong-boss | CC0 | 5.10 MB | `Presentation/SignalAudio/music_boss_2.mp3` 보스전 음악. 파일 이름만 바꿨다 |

음악은 상황마다 한 곡씩이다(`SignalHunterApp.MusicFor`): 메뉴 `music_menu`, 잡은 몬스터와의 전투 `music_battle_<번호>`, 보스전 `music_boss_<번호>`. 번호가 붙은 묶음은 전투가 시작될 때마다 그중 한 곡을 무작위로 고른다(`SignalAudio.Music`). 곡을 늘리려면 다음 번호 파일을 넣으면 된다. 탐색과 몰이에는 음악이 없다(몬스터 소리를 듣고 목소리를 인식하는 구간). 전투 승패가 정해지면 승리·패배 효과음을 위해 음악을 멈춘다. 일곱 곡 모두 메뉴 음악과 같은 설정(Vorbis 스트리밍)으로 임포트한다.

### 2026-11-25 교체분 (8비트 효과음)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `oga_512-sound-effects-8-bit-style.zip` | 512 Sound Effects (8-bit style) | Juhani Junkala (SubspaceAudio) | https://opengameart.org/content/512-sound-effects-8-bit-style | CC0 | 19.63 MB | 몰이: hunt_failure(sfx_sounds_negative1)·hunt_flash(sfx_sounds_button12)·hunt_startle(sfx_sounds_impact13). 주문: spell_wind(sfx_wpn_sword3)·spell_lightning(sfx_wpn_laser9)·spell_earth(sfx_exp_short_hard12)·spell_fire(sfx_exp_short_soft1)·spell_ice(sfx_sounds_high4)·spell_punch(sfx_wpn_punch4)·spell_cut(sfx_wpn_sword1). 전투(2026-11-26 추가, `Presentation/SignalAudio/battle_*`): battle_hit(sfx_exp_shortest_hard9, 마법 명중)·battle_miss(sfx_movement_jump12, 빗나감)·battle_tell(sfx_sound_nagger1, 보스 공격 예고)·battle_tick(sfx_sounds_Blip3, 예고 카운트다운 1초마다)·battle_hurt(sfx_sounds_impact11, 피격)·battle_dodge(sfx_movement_jump2, 회피). 주문 시전음 음량은 0.25에서 0.35로 올렸다(`ApplySignalSounds.cs`) |
| `oga_8-bit-sound-effects-library.zip` | 8-Bit Sound Effects Library | Little Robot Sound Factory | https://opengameart.org/content/8-bit-sound-effects-library | **CC BY 3.0** | 5.36 MB | 징글: win(Jingle_Win_00)·lose(Jingle_Lose_00)·craft(Jingle_Achievement_00, 제작 완료 팝업) |
| `oga_chiptune-sfx-pack/` (wav 12개) | Chiptune SFX Pack | FrogPog | https://opengameart.org/content/chiptune-sfx-pack | CC0 | 1.81 MB | levelup(level_up)·hunt_success(level_passed) |
| `kenney_interface-sounds.zip` | Interface Sounds | Kenney | https://kenney.nl/assets/interface-sounds | CC0 | 0.83 MB | 버튼을 누를 때 나는 소리 전부: click(click_001)·back(back_001)·confirm(select_001)·equip(drop_001)·error(minimize_008). 실패음은 2026-11-26에 바꿨다: 전에 쓰던 error_001(버즈)이 전투 효과음처럼 들린다는 피드백으로, 낮게 내려가는 부드러운 음(minimize_008)을 골랐다(길이·음높이·잡음 정도를 재서 고름). 제작 성공음(craft)은 이 팩이 아니라 Little Robot Sound Factory의 Jingle_Achievement_00이다: 제작 완료 팝업과 함께 나는 징글. 버튼 소리는 8비트 대신 "딸깍" 계열로 통일해 달라는 요청으로 다시 사용. OGG라서 `Tools/Setup/OggToWav.cs`로 WAV로 푼 뒤 빌드한다 |

22개 모두 `Tools/build_audio.py`가 **모노로 섞고, 앞뒤 무음을 자르고, 음량(RMS −26~−27 dBFS, 최대값 0.5 이하)을 맞춰** 16비트 WAV로 쓴다. 메뉴 소리 11개는 `Presentation/SignalAudio/`, 몰이 알림음 4개는 `Audio/Hunt/`, 주문 소리 7개는 `Audio/Spells/`에 둔다. 몰이 알림음과 주문 21개의 시전 소리 연결은 `Tools/Setup/ApplySignalSounds.cs`가 한다(주문은 속성별, 속성이 없으면 치기·베기로 나눔). 몬스터가 움직이는 소리와 오브젝트 소리(`Engine/Audio/`)는 소리로 위치를 찾는 규칙에 쓰이므로 그대로 둔다.

### 2026-11-25 추가분 (마법 이펙트)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `itch_nerijs-pvfx-foundry-1.2.0.zip` | PVFX Foundry 1.2.0 | nerijs (Pixel VFX Studio) | https://nerijs.itch.io/pvfx-foundry | CC0 1.0 (시트와 매니페스트. 압축 안 `LICENSE.txt`) | 28.26 MB | 253종 중 17종의 `lit/grid/sprite-sheet.png`를 그대로 사용(`pvfx_<분류>_<이름>.png`). 제작자가 페이지에 "AI Assisted"라고 밝혔다 |
| `oga_gothicvania-magic-pack-9.zip` | Gothicvania Magic Pack 9 | ansimuz (Luis Zuno) | https://opengameart.org/content/gothicvania-magic-pack-9 | CC0 | 0.08 MB | `spritesheets/Lightning.png`(낙뢰)·`Fire-bomb.png`(화염탄)를 그대로 사용 |
| `oga_codemanu-free-pixel-effects-pack.zip` | Free Pixel Effects Pack | CodeManu | https://opengameart.org/content/free-pixel-effects-pack | CC0 | 1.44 MB | `10_weaponhit`(충격파)·`19_freezing`(서리 폭풍) 시트를 그대로 사용 |

시트는 고치지 않고 이름만 바꿔 `Effects/Spells/`에 둔다(21장, 0.5 MB). 주문별 배정과 칸 수·프레임 수·길이·크기는 `Tools/build_fx.py`가 `Tools/spell_fx.tsv`에 쓰고, `Tools/Setup/ApplySpellEffects.cs`가 그 표를 읽어 주문에 연결한다. 전투는 정면에서 보므로 이펙트는 날아가지 않고 몬스터 위에 한 번 재생된다(`SpellEffects`). 번개·회오리·가시처럼 바닥에서 솟는 것은 발밑에, 나머지는 몸 가운데에 맞춘다.

```powershell
python Tools\build_fx.py <PVFX를 푼 폴더> <Magic Pack 9를 푼 폴더> <Free Pixel Effects Pack을 푼 폴더> ..\..\Assets\_Project\Games\SignalHunter
```

### 2026-11-25 추가분 (보스 모델)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `sketchfab_xjiyu-tree-monster.zip` | Tree Monster | xJiyu | https://sketchfab.com/3d-models/tree-monster-62d04a4782664a7299ead06ddf9ff497 | **CC BY 4.0** | 6.03 MB | `Models/Monsters/TreeMonster/` → 보스 2단계 성난 고목(`tree_boss`, 바람). 대기 Idle01, 공격 Attack01, 피격 Hit01. `source/Tree Monster.rar` 안의 FBX와 `textures/TreePrefMat.png` |
| `sketchfab_tranb95-oni-yokai.zip` | Oni Yokai | tranb95 | https://sketchfab.com/3d-models/oni-yokai-5d1d1a7069b54e5fa3e99243c3ce6052 | **CC BY 4.0** | 4.79 MB | `Models/Monsters/OniYokai/` → 보스 3단계 푸른 도깨비(`oni_boss`, 얼음). 대기 Idle, 공격 Alerted(제자리에서 몸을 일으킴. Jump Smash는 화면 밖으로 뛰어나가서 쓰지 않음), 피격 Flinch, 쓰러짐 Death |
| `sketchfab_tranb95-golem-yokai.zip` | Golem Yokai | tranb95 | https://sketchfab.com/3d-models/golem-yokai-d0804ef0be404d2d85f338b63da153b1 | **CC BY 4.0** | 9.48 MB | `Models/Monsters/GolemYokai/` → 보스 4단계 눈알 골렘(`golem_boss`, 번개). 대기 Idle, 공격 SmashSwipe (R), 피격 Flinch |

세 모델 모두 Sketchfab에 로그인해 원본 형식(FBX와 텍스처 PNG)으로 받아 `<이름>.fbx`·`<이름>.png`로 이름만 바꿔 넣었고 모델·텍스처는 고치지 않았다. 클립 이름의 `Armature|` 같은 앞머리를 떼고, 재질·애니메이터·프리팹과 보스 정의·전투 프로필·단계 항목을 `Tools/Setup/ApplyBosses.cs`가 만든다. 1단계 해골 병사는 그대로이고, 2단계였던 강화 두더지는 보스에서 빼고 자산(`Boss2.asset`·`Boss2Profile.asset`)도 지웠다.

### 그대로 쓰는 것 (2026-11-11)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용 |
|---|---|---|---|---|---|---|
| `quaternius_animated-monster-pack.zip` | Animated Monsters (박쥐·드래곤·해골·슬라임, 애니메이션 포함) | Quaternius | https://opengameart.org/content/lowpoly-animated-monsters | CC0 | 1.41 MB | 해골만 사용: `Models/Monsters/Skeleton/Skeleton.fbx` → `skeleton_boss.prefab`(보스 1단계, 높이 1로 맞추고 Idle·Attack 애니메이터 연결). 슬라임·드래곤은 적용해 봤으나 생김새가 징그럽다는 판단으로 제외, 박쥐는 비행형이라 제외 |

출처 표기는 게임 설정 화면의 출처 영역에 표시한다(`SignalHunterProgress`가 넣는 `ExtraCredits`).

## 받아 두었지만 게임에 쓰지 않는 것

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 상태 |
|---|---|---|---|---|---|---|
| `itch_kyrise-16x16-rpg-icons-v1.3.zip` | Kyrise's Free 16x16 RPG Icon Pack | Kyrise | https://kyrise.itch.io/kyrises-free-16x16-rpg-icon-pack | CC BY 4.0 | 0.90 MB | 재료 아이콘 보충용으로 받았으나 16×16이라 미적용. 쓰게 되면 출처 문구에 추가한다 |
| `kenney_ui-pack-adventure.zip` | UI Pack - Adventure | Kenney | https://kenney.nl/assets/ui-pack-adventure | CC0 | 0.58 MB | 2026-11-23 Crusenho UI로 교체되어 게임에서 뺌 |
| `kenney_rpg-audio.zip` | RPG Audio | Kenney | https://kenney.nl/assets/rpg-audio | CC0 | 0.96 MB | 2026-11-23 교체되어 게임에서 뺌 |
| `kenney_music-jingles.zip` | Music Jingles | Kenney | https://kenney.nl/assets/music-jingles | CC0 | 1.24 MB | 2026-11-23 교체되어 게임에서 뺌 |
| `game-icons/*.png` (18장) | 흰색 실루엣 아이콘 | Lorc, Delapouite | https://game-icons.net | CC BY 3.0 | 0.14 MB | 2026-11-23 Shikashi 도트 아이콘으로 교체되어 게임에서 뺌 |
| `itch_cyrex-universal-ui-soundpack.zip` | Universal UI/Menu Soundpack | Nathan Gibson (Cyrex Studios) | https://cyrex-studios.itch.io/universal-ui-soundpack | CC BY 4.0 | 4.67 MB | 2026-11-25 8비트 효과음으로 교체되어 게임에서 뺌 |
| `oga_fantasy-sound-effects-library.zip` | Fantasy Sound Effects Library | Little Robot Sound Factory | https://opengameart.org/content/fantasy-sound-effects-library | CC BY 3.0 | 31.02 MB | 2026-11-25 8비트 효과음으로 교체되어 게임에서 뺌 |
| `oga_inventory-sound-effects.zip` | Inventory Sound Effects | artisticdude (게시: Ogrebane) | https://opengameart.org/content/inventory-sound-effects | CC BY 3.0 (CC BY-SA 3.0·GPL 2.0/3.0 중 선택 가능, CC BY 3.0을 선택) | 0.52 MB | 2026-11-25 8비트 효과음으로 교체되어 게임에서 뺌 |
| `oga_the-old-tower-inn_loop.wav` | Medieval: The Old Tower Inn (루프) | RandomMind | https://opengameart.org/content/medieval-the-old-tower-inn | CC0 | 8.81 MB | 2026-11-25 Apple Cider로 교체되어 게임에서 뺌 |
| `oga_a-new-town.mp3` | A New Town (RPG Theme) | cynicmusic | https://opengameart.org/content/a-new-town-rpg-theme | CC0 | 0.77 MB | 미적용 |

## 받지 못한 것

- **Quaternius Ultimate Monsters Pack**(50종, CC0, https://quaternius.com/packs/ultimatemonsters.html): 배포처인 Google Drive가 "다운로드 할당량 초과"로 막혀 받지 못했다. 할당량이 풀리면 다시 시도한다. 그동안은 위의 4종 팩을 쓴다.
- **Crusenho Complete UI Essential Pack 정식판**(Wood·Paper 등 13개 테마, CC BY 4.0, $3.51 이상): 유료라 받지 않았다. 지금은 무료판 Flat 테마의 색을 바꿔 쓴다.

## 게임에 넣을 때

파일을 `Assets/_Project/Games/SignalHunter/` 아래로 옮기면 이 표의 "게임 내 사용" 칸을 갱신한다. 원본을 수정했으면(크기·색·자르기 등) 무엇을 바꿨는지 적는다. CC BY는 수정 여부 표시가 조건이다.

아이콘·UI 그림은 도트라서 임포트 설정을 Point 필터·압축 없음으로 둔다.

### 다시 만들기

`Downloads/`의 압축을 팩마다 `<폴더>/<압축 이름>/`(Crusenho는 `<폴더>/crusenho/`)에 푼 뒤 실행한다. `build_images.ps1`은 Shikashi 팩 아이콘 59장과 UI 그림을 만든다.

```powershell
powershell -File Tools\build_images.ps1 -Packs <푼 폴더> -Resources ..\..\Assets\_Project\Games\SignalHunter\Presentation
```

나머지 아이콘 13장은 7Soul1 압축을 `<푼 폴더>/oga_7soul1-496-rpg-icons/`에 풀고 실행한다.

```powershell
powershell -File Tools\build_soul_icons.ps1 -Packs <푼 폴더> -Resources ..\..\Assets\_Project\Games\SignalHunter\Presentation
```

앱 아이콘은 위에서 만든 배경 그림(`Presentation/SignalUI/backdrop.png`, CraftPix, OGA-BY 3.0)에서 산과 구름, 풀밭이 들어오게 잘라 만든다. 시그널 기본 아이콘이며, 논문용 몰헌트 빌드는 자기 아이콘을 적용한 뒤 복원한다.

```powershell
powershell -File Tools\build_app_icon.ps1 -Backdrop ..\..\Assets\_Project\Games\SignalHunter\Presentation\SignalUI\backdrop.png -Out ..\..\Assets\_Project\Games\SignalHunter\Icon
```

```powershell
python Tools\build_audio.py <512 팩을 푼 폴더> <8-Bit 팩을 푼 폴더> Downloads\oga_chiptune-sfx-pack <Kenney OGG를 WAV로 푼 폴더> ..\..\Assets\_Project\Games\SignalHunter
```

배경은 CraftPix 압축을 `<푼 폴더>/craftpix_nature/`에 풀고 실행한다.

```powershell
powershell -File Tools\build_backdrop.ps1 -Packs <푼 폴더> -Resources ..\..\Assets\_Project\Games\SignalHunter\Presentation
```
