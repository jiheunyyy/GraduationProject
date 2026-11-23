# 시그널 헌터 전용 에셋 출처

「들어라! AR 시그널 헌터」에만 쓰는 외부 에셋의 원본과 출처 기록이다. 두더지 게임의 에셋 기록(`ModelSources/README.md`)과 분리해 관리한다.

- 원본 압축·음원: `Downloads/`. Git에는 올리지 않는다(`.gitignore`). 필요하면 아래 표의 출처 주소에서 다시 받는다.
- 원본을 게임용 파일로 바꾸는 스크립트: `Tools/`
- 게임에 넣은 파일: `Assets/_Project/Games/SignalHunter/` 아래 전용 폴더
- 허용 라이선스: **CC0**(조건 없음), **CC BY**(출처 표기). CC BY-SA·NC·ND는 쓰지 않는다.
- CC BY 에셋을 쓰면 아래 표와 게임 설정 화면의 출처 영역에 제작자·제목·라이선스·수정 여부를 함께 적는다.

## 지금 게임에 쓰는 에셋

### 2026-11-23 교체분 (출처 표기형 도트 아이콘·UI·효과음)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `itch_shikashi-fantasy-icons-v2.zip` | Shikashi's Fantasy Icons Pack v2 | Matt Firth (shikashipx). 도안 일부는 game-icons.net 기반 | https://shikashipx.itch.io/shikashis-fantasy-icons-pack | **CC BY 4.0** | 2.00 MB | `Resources/SignalIcons/` 19장. 투명 배경 시트(`#1 - Transparent Icons.png`)에서 32×32 칸을 그대로 잘라 냄(색·모양 수정 없음). 칸 위치는 `Tools/build_images.ps1`의 표 |
| `itch_crusenho-complete-ui-essential-free.7z` | Complete UI Essential Pack (무료판, Flat 테마) | Crusenho Agus Hennihuno | https://crusenho.itch.io/complete-ui-essential-pack | **CC BY 4.0** | 0.04 MB | `Resources/SignalUI/` 8장(panel·panel_dark·button·card·slot·banner·tab_on·tab_off). Frame01a·Button02a_1·Button01a_1·FrameSlot01a·Banner01a·FrameMarker01a의 **색을 나무·양피지·붉은 리본 색으로 바꾸고 2배로 확대**함. 버튼 두 장은 위쪽 빈 4픽셀을 잘라 냄 |
| `itch_cyrex-universal-ui-soundpack.zip` | Universal UI/Menu Soundpack | Nathan Gibson (Cyrex Studios) | https://cyrex-studios.itch.io/universal-ui-soundpack | **CC BY 4.0** | 4.67 MB | `Resources/SignalAudio/` click(Wood Block1)·back(Wood Block2)·error(Modern4). **앞뒤 무음을 자르고 음량을 키움** |
| `oga_fantasy-sound-effects-library.zip` | Fantasy Sound Effects Library | Little Robot Sound Factory | https://opengameart.org/content/fantasy-sound-effects-library | **CC BY 3.0** | 31.02 MB | `Resources/SignalAudio/` win(Jingle_Win_00.mp3)·lose(Jingle_Lose_00.mp3)·levelup(Jingle_Achievement_00.mp3)는 원본 그대로, confirm(Menu_Select_00)·coins(Pickup_Gold_00)는 **16비트로 바꾸고 무음을 자름** |
| `oga_inventory-sound-effects.zip` | Inventory Sound Effects | artisticdude (게시: Ogrebane) | https://opengameart.org/content/inventory-sound-effects | **CC BY 3.0** (CC BY-SA 3.0·GPL 2.0/3.0 중 선택 가능, CC BY 3.0을 선택) | 0.52 MB | `Resources/SignalAudio/` craft(metal-clash)·equip(leather_inventory)·book(turn_page). **앞뒤 무음을 자르고 음량을 맞춤** |

### 2026-11-23 추가분 (글꼴·배경)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용과 수정 내용 |
|---|---|---|---|---|---|---|
| `github_mulmaru-v1.0.zip` | 물마루 (Mulmaru) v1.0 | Mushsooni | https://github.com/mushsooni/mulmaru | **SIL OFL 1.1** | 0.61 MB | `Resources/SignalFonts/Mulmaru.ttf`(수정 없음)와 라이선스 원문 `Mulmaru-LICENSE.txt`. 시그널 헌터의 모든 글씨(메뉴·헌팅 HUD)에 쓴다. 12px 도트 글꼴이라 화면에서 12px의 정수배 크기로만 그린다(`CozyGui.UseTypeface`). 두더지 게임은 메이플스토리체 그대로 |
| `oga_craftpix-simple-nature-pixel-background.zip` | Simple Nature Pixel Background for Video Game | CraftPix.net 2D Game Assets | https://opengameart.org/content/simple-nature-pixel-background-for-video-game | **OGA-BY 3.0** (출처 표기 필수. CC BY 3.0에서 DRM 금지 조항만 뺀 라이선스) | 0.44 MB | `Resources/SignalUI/backdrop.png`. 576×324 레이어 4장의 **왼쪽 384열을 잘라 384×640 세로 화면 아래쪽에 겹치고, 위쪽은 하늘색으로 채운 뒤 구름 띠를 한 번 더 넣음**(`Tools/build_backdrop.ps1`) |

OGA-BY 3.0은 이 프로젝트의 허용 목록(CC0·CC BY)에 이름이 없지만 조건이 출처 표기뿐이라 CC BY와 같은 방식으로 다룬다.

아이콘과 게임 ID의 짝: 털=pelts, 발톱=monster claw, 가죽 조끼=leather armour, 몸통 슬롯=iron armour, 몬스터 멈추기=hourglass, 위치 공개=magnifying glass, 골드=crown coin, 잠금=brass key(팩에 자물쇠가 없어 열쇠로 대신함), 불=ring of fire, 얼음=snowflake, 번개=lightning attack, 대지=tremor, 바람=gust of air, 무속성=hand casting magic, 홈=camping tent, 인벤토리=knapsack, 도감=book, 제작대=blacksmith, 헌팅=dual swords.

효과음은 직접 들어 보고 고른 것이 아니라 파일 이름과 길이·음높이 변화를 보고 골랐다. 어울리지 않는 소리는 같은 팩 안의 다른 파일로 바꾼다.

### 그대로 쓰는 것 (2026-11-11)

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 게임 내 사용 |
|---|---|---|---|---|---|---|
| `quaternius_animated-monster-pack.zip` | Animated Monsters (박쥐·드래곤·해골·슬라임, 애니메이션 포함) | Quaternius | https://opengameart.org/content/lowpoly-animated-monsters | CC0 | 1.41 MB | 해골만 사용: `Models/Monsters/Skeleton.fbx` → `skeleton_boss.prefab`(보스 1단계, 높이 1로 맞추고 Idle·Attack 애니메이터 연결). 슬라임·드래곤은 적용해 봤으나 생김새가 징그럽다는 판단으로 제외, 박쥐는 비행형이라 제외 |
| `oga_the-old-tower-inn_loop.wav` | Medieval: The Old Tower Inn (루프) | RandomMind | https://opengameart.org/content/medieval-the-old-tower-inn | CC0 | 8.81 MB | `Resources/SignalAudio/music_menu.wav` 메뉴 음악(Vorbis 스트리밍으로 임포트) |

출처 표기는 게임 설정 화면의 출처 영역에 표시한다(`SignalHunterProgress`가 넣는 `ExtraCredits`).

## 받아 두었지만 게임에 쓰지 않는 것

| 파일 | 제목 | 제작자 | 출처 | 라이선스 | 크기 | 상태 |
|---|---|---|---|---|---|---|
| `itch_kyrise-16x16-rpg-icons-v1.3.zip` | Kyrise's Free 16x16 RPG Icon Pack | Kyrise | https://kyrise.itch.io/kyrises-free-16x16-rpg-icon-pack | CC BY 4.0 | 0.90 MB | 재료 아이콘 보충용. 지금 재료 2종은 Shikashi 팩으로 충분해 미적용. 쓰게 되면 출처 문구에 추가한다 |
| `kenney_ui-pack-adventure.zip` | UI Pack - Adventure | Kenney | https://kenney.nl/assets/ui-pack-adventure | CC0 | 0.58 MB | 2026-11-23 Crusenho UI로 교체되어 게임에서 뺌 |
| `kenney_interface-sounds.zip` | Interface Sounds | Kenney | https://kenney.nl/assets/interface-sounds | CC0 | 0.83 MB | 2026-11-23 교체되어 게임에서 뺌 |
| `kenney_rpg-audio.zip` | RPG Audio | Kenney | https://kenney.nl/assets/rpg-audio | CC0 | 0.96 MB | 2026-11-23 교체되어 게임에서 뺌 |
| `kenney_music-jingles.zip` | Music Jingles | Kenney | https://kenney.nl/assets/music-jingles | CC0 | 1.24 MB | 2026-11-23 교체되어 게임에서 뺌 |
| `game-icons/*.png` (18장) | 흰색 실루엣 아이콘 | Lorc, Delapouite | https://game-icons.net | CC BY 3.0 | 0.14 MB | 2026-11-23 Shikashi 도트 아이콘으로 교체되어 게임에서 뺌 |
| `oga_a-new-town.mp3` | A New Town (RPG Theme) | cynicmusic | https://opengameart.org/content/a-new-town-rpg-theme | CC0 | 0.77 MB | 미적용 |

## 받지 못한 것

- **Quaternius Ultimate Monsters Pack**(50종, CC0, https://quaternius.com/packs/ultimatemonsters.html): 배포처인 Google Drive가 "다운로드 할당량 초과"로 막혀 받지 못했다. 할당량이 풀리면 다시 시도한다. 그동안은 위의 4종 팩을 쓴다.
- **Crusenho Complete UI Essential Pack 정식판**(Wood·Paper 등 13개 테마, CC BY 4.0, $3.51 이상): 유료라 받지 않았다. 지금은 무료판 Flat 테마의 색을 바꿔 쓴다.

## 게임에 넣을 때

파일을 `Assets/_Project/Games/SignalHunter/` 아래로 옮기면 이 표의 "게임 내 사용" 칸을 갱신한다. 원본을 수정했으면(크기·색·자르기 등) 무엇을 바꿨는지 적는다. CC BY는 수정 여부 표시가 조건이다.

아이콘·UI 그림은 도트라서 임포트 설정을 Point 필터·압축 없음으로 둔다.

### 다시 만들기

`Downloads/`의 압축을 팩마다 `<폴더>/<압축 이름>/`(Crusenho는 `<폴더>/crusenho/`)에 푼 뒤 실행한다.

```powershell
powershell -File Tools\build_images.ps1 -Packs <푼 폴더> -Resources ..\..\Assets\_Project\Games\SignalHunter\Resources
```

```powershell
python Tools\build_audio.py <푼 폴더> ..\..\Assets\_Project\Games\SignalHunter\Resources\SignalAudio
```

배경은 CraftPix 압축을 `<푼 폴더>/craftpix_nature/`에 풀고 실행한다.

```powershell
powershell -File Tools\build_backdrop.ps1 -Packs <푼 폴더> -Resources ..\..\Assets\_Project\Games\SignalHunter\Resources
```
