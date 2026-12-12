# 모델링 원본

Unity 밖에 보관하는 다운로드·Blender 원본입니다. 씬에서는 `Assets/_Project/Engine/Models/` 아래에 변환·복사한 파일을 사용합니다.

| 폴더/파일 | 원본 | 사용처 |
|---|---|---|
| `두더지/source/gif.fbx` | 리깅 두더지. Sketchfab의 [Whack-A-Mole Animations](https://sketchfab.com/3d-models/whack-a-mole-animations-95a0dc66906b4da585d390dd7ef46622) (애니메이션 gabrielmendesm, 모델 hugoolisanti, **CC BY 4.0**, 출처 표기 필수). 대학 과제 게임 *Batoupeira*용으로 공개된 모델. 2026-11-24에 미리보기 그림과 재질 이름(`Corpo_fofo` 등)·애니메이션 이름(`abrindo bracos`)으로 대조해 확인 | `Models/Mole/Mole.fbx` (`Tools/Setup/ApplyMoleCharacter.cs`). 시그널 헌터에서는 대지 속성 두더지가 이 모델이다. 나머지 네 몬스터는 2026-11-24에 Crazy Critter Crate 모델로 바꿨다(`ModelSources/SignalHunter/README.md`) |
| `두더지굴/dirt--hole/source/Dirt_Hole.glb` | 흙 굴. Sketchfab의 [Dirt_ Hole](https://sketchfab.com/3d-models/dirt--hole-82c981f92b6046f182392f22a7901938) (ajay123499210, **CC BY 4.0**, 출처 표기 필수). 2026-11-27에 Sketchfab 공개 API로 대조해 확인: 주소의 `dirt--hole`이 폴더 이름과 같고 면 440개·재질 2개·텍스처 없음이 파일과 일치 | `Models/DirtHole/` (`Tools/Export/ExportDirtHole.py`가 테두리와 흙 조각으로 나눠 FBX로 저장) |
| `두더지굴/small-mesa-rock-mound/` | 흙더미 후보. Sketchfab의 [Small Mesa Rock Mound](https://sketchfab.com/3d-models/small-mesa-rock-mound-8ec36afb0fc64db1bb48455ef5aafd24) (meeww, **CC BY 4.0**). 2026-11-27에 주소와 폴더 이름으로 확인 | 사용하지 않음 |
| `서바이벌 도구/source/plain.fbx` | 서바이벌 도구 묶음. Sketchfab의 [Low poly asset of ancient survival](https://sketchfab.com/3d-models/low-poly-asset-of-ancient-survival-0d8a7bd7a01d461b8d5c055b8b9ca6de) (Nerreya, **CC BY 4.0**, 출처 표기 필수). 2026-11-27에 Sketchfab 공개 API로 대조해 확인: 면 106,439개·재질 74개가 파일과 일치하고 오브젝트 이름(Traps, campfire, shelter, spear, workbench 등)이 설명의 구성과 같음 | `Traps.003`만 `Models/WoodenTrap/` (`Tools/Setup/ApplyWoodenTrap.cs`) |
| `rabbit.blend` | 예전 토끼 모델 | 사용하지 않음 (보관용) |
| `오브젝트/` | 터치 오브젝트 10종과 열매 5종의 원본 (Kenney CC0 FBX, poly.pizza GLB). 출처·라이선스 표는 `오브젝트/README.md` | `Models/Objects/` (`Tools/Setup/ApplyInteractiveObjects.cs`, GLB→OBJ는 `Tools/Export/ConvertGlbToObj.py`) |

## 음원 원본

`Audio/OriginalEffects/`는 Pixabay에서 내려받은 MP3 원본을 두는 로컬 폴더이다. Pixabay 콘텐츠 라이선스는 원본 파일만 따로 배포하는 것을 허용하지 않으므로 원본은 저장소에 넣지 않는다. `Tools/Setup/PrepareSounds.cs`가 이 경로를 읽어 Unity용 WAV를 만들며, 저장소에는 그 결과물인 `Assets/_Project/Engine/Audio/`의 편집본만 들어 있다. 변환을 다시 하려면 원본을 이 폴더에 내려받아 둔다.

| 파일 | 출처 | 라이선스 |
|---|---|---|
| 흙·모래·풀·돌·나무·물(이동음), 굴, 놀람·성공·실패·손전등의 원본 (로컬 `Audio/OriginalEffects/`, 저장소에는 편집본만 포함) | Pixabay | Pixabay 콘텐츠 라이선스 |
| `Assets/_Project/Engine/Audio/Objects/cue_sensor_notification.mp3` (센서 알림음) | Pixabay의 "New Notification 010" (Universfield, 원본 파일 `universfield-new-notification-010-352755.mp3`) | Pixabay 콘텐츠 라이선스 |
