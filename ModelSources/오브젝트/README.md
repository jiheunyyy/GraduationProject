# 터치 오브젝트 모델 원본 (2026-10-28)

게임에서는 `Assets/_Project/Engine/Models/Objects/<이름>/`의 변환본과 프리팹을 쓴다. 프리팹·머티리얼·정의 에셋은
`Tools/Setup/ApplyInteractiveObjects.cs`가 만든다(크기 규칙: 큰 것 0.35 m, 작은 것 0.18 m, 열매 0.05~0.10 m).
GLB는 `Tools/Export/ConvertGlbToObj.py`로 OBJ로 바꿨다(정적 메시, 색·텍스처 유지, 애니메이션 제거).

## 라이선스

| 출처 | 라이선스 | 표기 |
| --- | --- | --- |
| Kenney (Nature Kit 2.1, Food Kit 2.0) | CC0 | 선택 |
| Quaternius, BlenderVoyage (poly.pizza) | CC0 | 선택 |
| Poly by Google, Daisuke Takeoka, Sean Morris, madtrollstudio (poly.pizza) | CC BY 3.0 | **필수** — 게임 설정의 "출처" 탭에 표기 |
| SunnyBuns (Sketchfab) | CC BY 4.0 | **필수** — 같은 줄에 표기 |

## 오브젝트

| 게임 오브젝트 | 파일 | 출처 | 라이선스 |
| --- | --- | --- | --- |
| 종(나무 틀에 매단 종) | `Sketchfab/Bell_SunnyBuns/source/Bell.fbx` + BaseColor 텍스처 | SunnyBuns, https://sketchfab.com/3d-models/bell-4c807f646add4388b69270339429293d | CC BY 4.0 |
| 채소 바구니 | `PolyPizza/FruitCrate_BlenderVoyage.glb` | BlenderVoyage, https://poly.pizza/m/aXulVWHOeV | CC0 |
| 채소 바구니의 당근 | `Kenney_FoodKit/carrot.fbx` | Kenney Food Kit | CC0 |
| 눈사람 | `PolyPizza/Snowman_SeanMorris.glb` | Sean Morris, https://poly.pizza/m/4rEa4fmmQuM | CC BY 3.0 |
| 소나무 | `Kenney_NatureKit/tree_pineDefaultA.fbx` | Kenney Nature Kit | CC0 |
| 소나무의 솔방울 | `PolyPizza/PineCone_PolyByGoogle.glb` | Poly by Google, https://poly.pizza/m/06dagPn-QYn | CC BY 3.0 |
| 벌통 | `PolyPizza/Beehive_DaisukeTakeoka.glb` | Daisuke Takeoka ("030"), https://poly.pizza/m/6HyfdTfc-SZ | CC BY 3.0 |
| 사과나무 | `Kenney_NatureKit/tree_default.fbx` | Kenney Nature Kit | CC0 |
| 사과나무의 사과 | `Kenney_FoodKit/apple.fbx` | Kenney Food Kit | CC0 |
| 개구리 | `PolyPizza/Frog_madtroll.glb` | madtrollstudio, https://poly.pizza/m/R8nvw5DskS | CC BY 3.0 |
| 미끼통 | `PolyPizza/Bucket_Quaternius.glb` | Quaternius, https://poly.pizza/m/83obI9bNun | CC0 |
| 미끼통의 물고기 | `Kenney_FoodKit/fish.fbx` | Kenney Food Kit | CC0 |
| 허수아비 | `PolyPizza/Scarecrow_PolyByGoogle.glb` | Poly by Google, https://poly.pizza/m/7qFs_DjjuVp | CC BY 3.0 |
| 참나무 | `Kenney_NatureKit/tree_oak.fbx` | Kenney Nature Kit | CC0 |
| 참나무의 도토리 | `PolyPizza/Acorn_PolyByGoogle.glb` | Poly by Google, https://poly.pizza/m/cQ-FnrdHHVw | CC BY 3.0 |

바이옴 가장자리 장식(3~7 cm, 세 칸마다 하나, Kenney Nature Kit CC0): 눈밭 `stone_smallA/B`, 꽃밭 `flower_purpleA/redA/yellowA`, 늪 `mushroom_tan`·`lily_small`·`grass_leafs`, 낙엽 `mushroom_red`·`log`. `Kenney_NatureKit/`에 원본, `Models/Objects/Decor/`에 프리팹.

앱 아이콘: `Tools/Verification/RenderObjectPreviews.cs`의 `RenderIcon`이 두더지 프리팹을 크림색 배경에 렌더해 `Textures/Icon/app_icon.png`로 저장하고 기본 아이콘으로 등록한다.

팩 전체: Kenney Nature Kit https://kenney.nl/assets/nature-kit (OpenGameArt 미러 `Nature Kit (2.1).zip`),
Kenney Food Kit https://kenney.nl/assets/food-kit (OpenGameArt 미러 `kenney_food-kit.zip`). 여기에는 쓰는 파일만 복사했다.
Kenney 나무의 잎·줄기 색은 FBX 값(민트·살구색)을 쓰지 않고 설정 스크립트에서 초록·갈색으로 바꾼다.

## 바이옴 타일 텍스처 (`Textures/`, 전부 CC0)

`Tools/Setup/ApplyBiomeTextures.cs`가 256 px로 줄이고 채도·명도를 맞춰 `Assets/_Project/Engine/Textures/Biomes/biome_<id>.png`로 저장한 뒤 바이옴 정의에 연결한다. 한 칸(0.1 m)에 한 번 반복된다.

| 바이옴 | 원본 | 출처 | 라이선스 |
| --- | --- | --- | --- |
| 눈밭 | `Danimal/Suelo_nieve.jpg` | Danimal, "4 cartoony terrains textures", https://opengameart.org/content/4-cartoony-terrains-textures | CC0 |
| 꽃밭 | `Cethiel/Grass_03.png` | Cethiel, "Tileable Grass Textures - Set 2", https://opengameart.org/content/tileable-grass-textures-set-2 | CC0 |
| 늪 | `Cethiel/Dirt_01.png` | Cethiel, "Tileable Dirt Textures", https://opengameart.org/content/tileable-dirt-textures | CC0 |
| 낙엽 | `Cethiel/Dirt_04.png` | 위와 같음 | CC0 |

## 효과음 (`Sounds/`)

`Tools/Setup/PrepareSounds.cs`의 `ApplyObjects`가 다듬어(모노, 무음 제거, 음량 맞춤, 반복음은 짧은 녹음 여러 개를 이어 붙여 크로스페이드) `Assets/_Project/Engine/Audio/Objects/`에 wav로 저장하고 정의·바이옴·설정에 연결한다. 터치음과 효과음은 터치 순간에 함께 난다.

FLAC 원본은 `python Tools/Export/ConvertFlacToWav.py <flac 폴더> <출력 폴더>`로 변환했다(soundfile·numpy 필요).

| 쓰임 | 파일 | 출처 | 라이선스 |
| --- | --- | --- | --- |
| 종 터치, 바구니·벌통 터치(나무), 눈사람 터치(쿵), 열매·먹이 낙하(plop), 개구리·미끼통 물소리 | `rubberduck_100cc0/*.ogg` | rubberduck, "100 CC0 SFX", https://opengameart.org/content/100-cc0-sfx | CC0 |
| 늪 반복음(진흙 발소리 6개) | `rubberduck_mud/mud_01~06.ogg` | rubberduck, "25 CC0 mud sfx", https://opengameart.org/content/25-cc0-mud-sfx | CC0 |
| 낙엽 반복음 | `TinyWorlds_steps/leaves01~02.ogg` | TinyWorlds, https://opengameart.org/content/different-steps-on-wood-stone-leaves-gravel-and-mud | CC0 |
| 허수아비 효과(까마귀) | `IgnasD/Crows.ogg` | IgnasD, https://opengameart.org/content/crows-singing | CC0 |
| 나무 흔들림 3종(잎 바스락) | `qubodup_rustle/rustle02·05·16.wav` (FLAC에서 변환, 20개 보관) | qubodup, https://opengameart.org/content/20-rustles-dry-leaves | CC0 |
| 눈밭 반복음(젖은 눈 발소리 7개) | `qubodup_wet_snow/snow_step_wet-*.wav` (FLAC에서 변환) | qubodup, https://opengameart.org/content/9-wet-snow-steps | CC0 |
| (예비) 눈 발소리 | `IgnasD/SnowWalk*.ogg` | IgnasD, https://opengameart.org/content/walking-on-snow-sound | CC0 |
| 개구리 터치 | `EZduzziteh_frog/croak_01.mp3` | EZduzziteh, https://opengameart.org/content/frog-croaks | CC0 |
| 벌통 효과(벌) | `IMadeIt_bee/bee.wav` | IMadeIt, https://opengameart.org/content/single-bee-sound | CC BY 3.0 (첫 화면 표기) |
| 꽃밭 반복음(풀·모래 발소리 6개) | `Fantozzi_footsteps/Fantozzi-SandL1~3.ogg`, `Fantozzi-SandR1~3.ogg` (묶음의 돌 발소리 6개와 FLAC은 보관하지 않음) | Fantozzi, "Fantozzi's Footsteps (Grass/Sand & Stone)", https://opengameart.org/content/fantozzis-footsteps-grasssand-stone | CC0 |
| 미끼통 터치(양동이), 허수아비 터치(삐걱) | `Kenney_RPG/metalPot1.ogg`, `creak1.ogg` | Kenney, "50 RPG sound effects", https://opengameart.org/content/50-rpg-sound-effects | CC0 |
| 미끼 신호음, 센서 신호음 | `Kenney_Interface/pluck_001.ogg`, `bong_001.ogg` | Kenney, "Interface Sounds", https://opengameart.org/content/interface-sounds | CC0 |

## 안 쓴 후보

- 종: poly.pizza의 종은 낱개·손잡이 종·종탑뿐이라 Sketchfab에서 사용자가 직접 받은 모델을 썼다(5.5k 삼각형, 노멀·거칠기·금속·변위 맵은 쓰지 않아 보관하지 않고 BaseColor만 남겼다).

- 벌통: poly.pizza의 CC0 "Honey Comb"(hat_my_guy)은 바닥에 눕는 평판이라 제외. 양봉 상자형 CC0 모델은 없어 CC BY 모델을 썼다.
- 눈사람: 유일한 CC0 후보(Polygonal Mind)는 팔다리가 긴 캐릭터형이라 제외하고 고전형 CC BY 모델을 썼다.
- 개구리: Quaternius CC0 개구리(4920 삼각형, 리깅)는 사실형이라 제외하고 CC BY 모델(1262 삼각형, 텍스처)을 썼다.
