# 터치 오브젝트 모델 원본 (2026-10-28)

게임에서는 `Assets/_Project/Prototype/Models/Objects/<이름>/`의 변환본과 프리팹을 쓴다. 프리팹·머티리얼·정의 에셋은
`AgentScripts/Setup/ApplyInteractiveObjects.cs`가 만든다(크기 규칙: 큰 것 0.35 m, 작은 것 0.18 m, 열매 0.05~0.10 m).
GLB는 `AgentScripts/Export/ConvertGlbToObj.py`로 OBJ로 바꿨다(정적 메시, 색·텍스처 유지, 애니메이션 제거).

## 라이선스

| 출처 | 라이선스 | 표기 |
| --- | --- | --- |
| Kenney (Nature Kit 2.1, Food Kit 2.0) | CC0 | 선택 |
| Quaternius, BlenderVoyage (poly.pizza) | CC0 | 선택 |
| Poly by Google, Daisuke Takeoka, Sean Morris, madtrollstudio (poly.pizza) | CC BY 3.0 | **필수** — 앱 첫 화면 하단에 표기 |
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

팩 전체: Kenney Nature Kit https://kenney.nl/assets/nature-kit (OpenGameArt 미러 `Nature Kit (2.1).zip`),
Kenney Food Kit https://kenney.nl/assets/food-kit (OpenGameArt 미러 `kenney_food-kit.zip`). 여기에는 쓰는 파일만 복사했다.
Kenney 나무의 잎·줄기 색은 FBX 값(민트·살구색)을 쓰지 않고 설정 스크립트에서 초록·갈색으로 바꾼다.

## 바이옴 타일 텍스처 (`Textures/`, 전부 CC0)

`AgentScripts/Setup/ApplyBiomeTextures.cs`가 256 px로 줄이고 채도·명도를 맞춰 `Assets/_Project/Prototype/Textures/Biomes/biome_<id>.png`로 저장한 뒤 바이옴 정의에 연결한다. 한 칸(0.1 m)에 한 번 반복된다.

| 바이옴 | 원본 | 출처 | 라이선스 |
| --- | --- | --- | --- |
| 눈밭 | `Danimal/Suelo_nieve.jpg` | Danimal, "4 cartoony terrains textures", https://opengameart.org/content/4-cartoony-terrains-textures | CC0 |
| 꽃밭 | `Cethiel/Grass_03.png` | Cethiel, "Tileable Grass Textures - Set 2", https://opengameart.org/content/tileable-grass-textures-set-2 | CC0 |
| 늪 | `Cethiel/Dirt_01.png` | Cethiel, "Tileable Dirt Textures", https://opengameart.org/content/tileable-dirt-textures | CC0 |
| 낙엽 | `Cethiel/Dirt_04.png` | 위와 같음 | CC0 |

## 안 쓴 후보

- 종: poly.pizza의 종은 낱개·손잡이 종·종탑뿐이라 Sketchfab에서 사용자가 직접 받은 모델을 썼다(5.5k 삼각형, 노멀·거칠기·금속·변위 맵은 쓰지 않아 보관하지 않고 BaseColor만 남겼다).

- 벌통: poly.pizza의 CC0 "Honey Comb"(hat_my_guy)은 바닥에 눕는 평판이라 제외. 양봉 상자형 CC0 모델은 없어 CC BY 모델을 썼다.
- 눈사람: 유일한 CC0 후보(Polygonal Mind)는 팔다리가 긴 캐릭터형이라 제외하고 고전형 CC BY 모델을 썼다.
- 개구리: Quaternius CC0 개구리(4920 삼각형, 리깅)는 사실형이라 제외하고 CC BY 모델(1262 삼각형, 텍스처)을 썼다.
