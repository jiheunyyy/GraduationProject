# 들어라! AR 시그널 헌터

**Listen Up! AR Signal Hunter** · Unity로 만든 Android용 AR 게임입니다.

방 바닥을 휴대폰으로 스캔하면 그 위가 사냥터가 됩니다. 땅속에 숨은 몬스터를 소리와 진동으로 찾아 몰아서 포획하고, 가위·바위·보 손동작을 이어 마법을 써서 토벌합니다. 얻은 재료로 아이템과 장비를 만들어 단계별 보스에 도전합니다.

<p>
  <img src="Docs/Images/SignalHunterUi/02_home.png" width="19%" alt="홈 화면">
  <img src="Docs/Images/SignalHunterUi/03_hunting.png" width="19%" alt="헌팅 선택">
  <img src="Docs/Images/SignalHunterUi/05_boss_battle.png" width="19%" alt="보스전">
  <img src="Docs/Images/SignalHunterUi/08_codex_monsters.png" width="19%" alt="몬스터 도감">
  <img src="Docs/Images/SignalHunterUi/10_crafting.png" width="19%" alt="제작대">
</p>

화면 사진은 Unity 에디터의 세로 화면 미리보기입니다. 보스전 사진은 카메라 영상 없이 찍은 것이라 배경이 검습니다. 다른 화면은 [`Docs/Images/SignalHunterUi`](Docs/Images/SignalHunterUi)에 있습니다.

## 게임 흐름

1. **탐험**: 바닥을 스캔하면 바닥 색에 따라 지형이 나뉘고, 가장 넓은 지형을 좋아하는 몬스터가 더 잘 나타납니다. 몬스터는 땅속에 있어 보이지 않습니다. 소리와 진동으로 위치를 짐작하고, 음성 주문과 설치 도구로 몰아서 포획합니다.
2. **전투**: 포획한 몬스터나 보스와 싸웁니다. 카메라에 가위·바위·보를 조합해서 보여 주면 그 조합에 맞는 마법이 나갑니다. 지금은 1~3동작 조합 21가지가 있습니다.
3. **성장**: 이기면 경험치·골드·재료·제작법을 얻습니다. 제작대에서 소모품과 장비를 만들고, 속성 상성에 맞춰 장비를 갈아입습니다.
4. **보스전**: 단계마다 다른 보스가 나오며, 보스는 반격합니다.

탐험과 보스전은 각각 AP·BP를 쓰고 10분에 하나씩 충전됩니다.

## 기술 구성

| 영역 | 사용한 것 |
|---|---|
| 엔진 | Unity 6000.6.4f1, Universal Render Pipeline 17.6 |
| AR | AR Foundation 6.6.2 (ARCore), 바닥 평면 인식·깊이·가림 처리 |
| 손동작 인식 | MediaPipeUnityPlugin 0.16.3의 Gesture Recognizer (기기 안에서 처리) |
| 음성 인식 | Android 기기 내 한국어 음성 인식. 음성은 서버로 보내거나 저장하지 않습니다 |
| 공간 음향 | Steam Audio |
| 저장 | JSON 파일. 형식 검사, 백업에서 복구, 손상 파일 보존 |
| 검증 | Unity CLI로 실행하는 편집·플레이 모드 검증 스크립트 ([`Tools`](Tools/README.md)) |

게임 규칙(몰이, 전투, 바닥 분류, 진행도)은 `ArHunt.Core` 어셈블리로 따로 묶고, 화면·AR·소리는 그 바깥의 `ArHunt.Engine`에서 연결했습니다. 시그널 헌터의 코드는 다시 `SignalHunter` 어셈블리로 나눠, 규칙 ← 엔진 ← 게임의 한 방향으로만 참조합니다. 계층과 클래스가 어떻게 나뉘어 있는지는 [설계 개요](Docs/Architecture.md)에 있습니다.

## 실행과 빌드

1. [Git LFS](https://git-lfs.com/)를 설치한 뒤 저장소를 받습니다. MediaPipe 패키지(277 MB)가 LFS에 있습니다.
2. Unity **6000.6.4f1**과 Android Build Support로 프로젝트를 엽니다.
3. 메뉴 `Signal Hunter > Open Game`으로 `SignalHunter_Main` 씬을 열고 Play를 누릅니다. 에디터에서는 카메라 대신 시험용 바닥으로 동작합니다.
4. Android APK는 메뉴 `Signal Hunter > Build Android APK`로 만듭니다. 결과는 `Builds/Android/SignalHunter.apk`입니다.

AR과 손동작·음성 인식은 ARCore를 지원하는 Android 기기가 있어야 합니다. iOS는 빌드해 보지 않았습니다.

## 저장소 구조

| 폴더 | 내용 |
|---|---|
| [`Assets/_Project/Games/SignalHunter`](Assets/_Project/Games/SignalHunter/README.md) | 이 게임의 화면, 성장·도감·제작, 전용 데이터, 씬, 빌드 |
| [`Assets/_Project/Engine`](Assets/_Project/Engine/README.md) | 두 게임이 함께 쓰는 플레이 코드(AR, 몰이, 전투, 손동작·음성 입력, 소리·진동)와 모델·소리·글꼴 |
| [`Assets/_Project/Games/MoleHunt`](Assets/_Project/Games/MoleHunt/README.md) | 먼저 만든 「두더지 몰이」의 씬과 데이터 |
| `Assets/Plugins`, `Packages` | 외부 플러그인과 패키지 |
| [`Tools`](Tools/README.md) | 검증·에셋 설정·변환 스크립트. 게임 빌드에는 들어가지 않습니다 |
| [`Docs`](Docs/README.md) | 설계 개요, 기능별 설계 문서, 시험 안내, 단계별 개발 기록 |
| [`ModelSources`](ModelSources/README.md) | 모델·음원 원본과 출처·라이선스 기록 |

시그널 헌터가 프로젝트 기본 씬과 Android 제품입니다. 논문용 두더지 몰이는 시그널 헌터의 공통 바이옴·몬스터 정의를 참조합니다. 먼저 만든 「두더지 몰이」(`MoleHunt_Main` 씬)에서 AR 몰이와 전투를 완성했고, 「시그널 헌터」는 그 위에 성장·도감·제작·보스 단계를 더한 게임입니다. 두 게임은 저장 폴더와 Android 패키지 이름이 서로 다릅니다.

## 검증

규칙과 저장, 화면 흐름은 스크립트로 검사합니다. Unity 에디터를 연 상태에서 실행합니다.

```powershell
.\Tools\Verification\RunVerification.ps1 -Suite SignalCore
```

```powershell
.\Tools\Verification\RunVerification.ps1 -Suite SignalRuntime
```

검증은 Unity Test Framework의 테스트로 돌아가며, 에디터의 Test Runner 창에서도 같은 테스트를 실행할 수 있습니다. `SignalCore`는 편집 모드에서 돌고, `SignalRuntime`은 스스로 `SignalHunter_Main` 씬을 열어 Play에 들어갔다가 끝나면 멈춥니다. 검증은 임시 저장소를 써서 실제 진행도를 건드리지 않습니다. 묶음별 내용은 [검증 진입점 목록](Tools/Verification/EntryPoints.md)에 있습니다.

실기기 시험 기록과 남은 확인 항목은 [`Docs/Testing`](Docs/Testing)과 [`Docs/Archive`](Docs/Archive)의 단계별 기록에 있습니다.

## 문서

- [설계 개요](Docs/Architecture.md): 계층, 핵심 클래스, 게임과 엔진의 경계
- [메인 화면과 성장 규칙](Docs/Design/Main-Screen.md)
- [몬스터 선택·도감·획득 경로](Docs/Design/Monster-Database.md)
- [일반 몬스터와 보스의 공통 전투](Docs/Design/Shared-Monster-Combat.md)
- [손동작 조합 마법 기획](Docs/Design/Attack-Magic-Design.md), [손동작 인식](Docs/Design/HandGestureIntegration.md)
- [UI 디자인 기준](Docs/Design/UI-Design-Guide.md)
- [전체 문서 목록](Docs/README.md)

## 외부 에셋과 라이선스

직접 만들지 않은 그림·소리·글꼴·모델·라이브러리와 그 출처입니다. 출처 표기가 조건인 것은 게임 설정 화면의 출처 영역에도 표시합니다.

| 종류 | 이름 | 제작자 | 라이선스 |
|---|---|---|---|
| 글꼴 | 물마루 | Mushsooni | SIL OFL 1.1 |
| 글꼴 | 메이플스토리체, Noto Sans CJK KR | 넥슨, Google | 각 글꼴의 라이선스 (`Assets/_Project/Engine/Resources/Fonts`) |
| 메뉴 UI | Complete UI Essential Pack (색 변경·확대) | Crusenho | CC BY 4.0 |
| 아이콘 | Shikashi's Fantasy Icons Pack (한 장은 색 변경) | Matt Firth (shikashipx), game-icons.net 도안 기반 | CC BY 4.0 |
| 아이콘 | 496 pixel art icons for medieval/fantasy RPG (잘라 내기, 일부 색 변경) | Henrique Lazarini (7Soul1) | CC0 |
| 배경 | Simple Nature Pixel Background (세로 화면용 재배치) | CraftPix.net | OGA-BY 3.0 |
| 전투·몰이 효과음 | 512 Sound Effects (8-bit style) (편집) | Juhani Junkala | CC0 |
| 징글 | 8-Bit Sound Effects Library (편집) | Little Robot Sound Factory | CC BY 3.0 |
| 징글 | Chiptune SFX Pack (편집) | FrogPog | CC0 |
| 버튼 효과음 | Interface Sounds (편집) | Kenney | CC0 |
| 마법 이펙트 | PVFX Foundry (제작자가 AI 보조 사용을 밝힘) | nerijs (Pixel VFX Studio) | CC0 |
| 마법 이펙트 | Gothicvania Magic Pack 9 | ansimuz (Luis Zuno) | CC0 |
| 마법 이펙트 | Free Pixel Effects Pack | CodeManu | CC0 |
| 메뉴 음악 | Apple Cider | Zane Little Music | CC0 |
| 전투 음악 | Chiptune Adventures 네 곡 (전투마다 무작위) | Juhani Junkala | CC0 |
| 보스전 음악 | Great Boss, 8-bit Danger!! Strong Boss (보스전마다 무작위) | Spring Spring, HydroGene | CC0 |
| 모델 | 두더지 (Whack-A-Mole Animations, 색 변경) | gabrielmendesm (애니메이션), hugoolisanti (모델) | CC BY 4.0 |
| 모델 | 성난 고목 (Tree Monster) | xJiyu | CC BY 4.0 |
| 모델 | 푸른 도깨비·눈알 골렘 (Oni Yokai·Golem Yokai) | tranb95 | CC BY 4.0 |
| 모델 | 버럭버섯·솔방울돼지·허수까마귀·주먹찔레 (Crazy Critter Crate의 Madcap·Swinecone·Deadweight·Rosehips, 전시용 바닥 제거) | Moped | CC BY 4.0 |
| 모델 | 보스·오브젝트 | Kenney, Quaternius, BlenderVoyage (CC0), Poly by Google, Daisuke Takeoka, Sean Morris, madtrollstudio (CC BY 3.0), SunnyBuns (CC BY 4.0) | 표기한 대로 |
| 모델 | 굴 (Dirt_ Hole, 조각으로 분리) | ajay123499210 | CC BY 4.0 |
| 모델 | 나무 덫 (Low poly asset of ancient survival에서 덫 하나만 사용) | Nerreya | CC BY 4.0 |
| 게임 효과음 | 몰이·오브젝트 소리 | rubberduck, TinyWorlds, IgnasD, qubodup, EZduzziteh, Fantozzi, Kenney (CC0), IMadeIt (CC BY 3.0) | 표기한 대로 |
| 게임 효과음 | 센서 알림음 (New Notification 010) | Universfield (Pixabay) | Pixabay 콘텐츠 라이선스 |
| 게임 효과음 | 몬스터 이동음 6종·굴 소리 (편집) | Pixabay | Pixabay 콘텐츠 라이선스 |
| 라이브러리 | MediaPipeUnityPlugin, MediaPipe | homuler, Google | MIT, Apache 2.0 (`Assets/StreamingAssets/ThirdPartyNotices`) |
| 라이브러리 | Steam Audio | Valve | Apache 2.0 (`Assets/StreamingAssets/ThirdParty/SteamAudio`) |

파일별 출처 주소와 수정 내용은 [시그널 헌터 에셋 기록](ModelSources/SignalHunter/README.md), [모델 원본 기록](ModelSources/README.md), [오브젝트 모델 기록](ModelSources/오브젝트/README.md)에 있습니다. 내려받은 원본 압축은 저장소에 넣지 않았습니다.

## AI 도구 사용

이 프로젝트는 AI 코딩 도구(Claude Code, Codex)를 써서 개발했습니다.

- 코드 작성과 수정, 검증 스크립트, 문서 초안, 무료 에셋 조사와 적용에 AI 도구를 썼습니다.
- AI 도구와 함께 만든 커밋에는 `Co-Authored-By` 표기가 남아 있습니다.
- `Tools`는 Unity CLI로 실행하는 검증·설정 스크립트입니다. 검증과 에셋 생성 과정을 재현할 수 있도록 저장소에 포함합니다.
- `.claude`, `.agents`, `.codex` 등의 에이전트 설정·스킬과 인수인계 메모는 로컬 개발용이며 Git 추적에서 제외합니다.
- 게임 기획, 단계마다의 결정, 실기기 시험은 작성자가 했습니다. 그 과정은 [`Docs/Archive`](Docs/Archive)의 단계별 기록에 남아 있습니다.
