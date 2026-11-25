# 모델링 원본

Unity 밖에 보관하는 다운로드·Blender 원본입니다. 씬에서는 `Assets/_Project/Prototype/Models/` 아래에 변환·복사한 파일을 사용합니다.

| 폴더/파일 | 원본 | 사용처 |
|---|---|---|
| `두더지/source/gif.fbx` | 리깅 두더지. Sketchfab의 [Whack-A-Mole Animations](https://sketchfab.com/3d-models/whack-a-mole-animations-95a0dc66906b4da585d390dd7ef46622) (애니메이션 gabrielmendesm, 모델 hugoolisanti, **CC BY 4.0**, 출처 표기 필수). 대학 과제 게임 *Batoupeira*용으로 공개된 모델. 2026-11-24에 미리보기 그림과 재질 이름(`Corpo_fofo` 등)·애니메이션 이름(`abrindo bracos`)으로 대조해 확인 | `Models/Mole/Mole.fbx` (`AgentScripts/Setup/ApplyMoleCharacter.cs`). 시그널 헌터에서는 대지 속성 두더지가 이 모델이다. 나머지 네 몬스터는 2026-11-24에 Crazy Critter Crate 모델로 바꿨다(`ModelSources/SignalHunter/README.md`) |
| `두더지굴/dirt--hole/source/Dirt_Hole.glb` | 흙 굴 | `Models/DirtHole/` (`AgentScripts/Export/ExportDirtHole.py`) |
| `두더지굴/small-mesa-rock-mound/` | 흙더미 후보 | 사용하지 않음 |
| `서바이벌 도구/source/plain.fbx` | 서바이벌 도구 묶음 | `Traps.003`만 `Models/WoodenTrap/` (`AgentScripts/Setup/ApplyWoodenTrap.cs`) |
| `rabbit.blend` | 예전 토끼 모델 | 사용하지 않음 (보관용) |
| `오브젝트/` | 터치 오브젝트 10종과 열매 5종의 원본 (Kenney CC0 FBX, poly.pizza GLB). 출처·라이선스 표는 `오브젝트/README.md` | `Models/Objects/` (`AgentScripts/Setup/ApplyInteractiveObjects.cs`, GLB→OBJ는 `AgentScripts/Export/ConvertGlbToObj.py`) |

## 음원 원본

`Audio/OriginalEffects/`는 기존 프로젝트 루트 `효과음/`에서 옮긴 MP3 원본이다. `AgentScripts/Setup/PrepareSounds.cs`가 이 경로를 읽어 Unity용 WAV를 만든다. 원본과 라이선스는 삭제하지 않는다.
