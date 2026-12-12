# 들어라! AR 시그널 헌터

졸업 프로젝트로 만든 Android용 AR 게임입니다. Unity로 만들었습니다.

방바닥을 휴대폰으로 비추면 그 자리가 사냥터가 됩니다. 몬스터는 땅속에 숨어 있어서 보이지 않고, 소리와 진동만으로 어디 있는지 짐작해야 합니다. 찾아낸 몬스터는 몰아서 잡고, 카메라 앞에서 가위바위보 손동작을 이어 마법을 써서 쓰러뜨립니다.

<p>
  <img src="Docs/Images/SignalHunterUi/02_home.png" width="19%" alt="홈 화면">
  <img src="Docs/Images/SignalHunterUi/03_hunting.png" width="19%" alt="헌팅 선택">
  <img src="Docs/Images/SignalHunterUi/05_boss_battle.png" width="19%" alt="보스전">
  <img src="Docs/Images/SignalHunterUi/08_codex_monsters.png" width="19%" alt="몬스터 도감">
  <img src="Docs/Images/SignalHunterUi/10_crafting.png" width="19%" alt="제작대">
</p>

사진은 Unity 에디터에서 찍은 화면입니다. 보스전은 카메라 영상 없이 찍어서 배경이 검게 나왔습니다. 나머지 화면은 [`Docs/Images/SignalHunterUi`](Docs/Images/SignalHunterUi)에 있습니다.

## 게임은 이렇게 진행됩니다

바닥을 스캔하면 바닥 색에 따라 지형이 정해지고, 지형마다 잘 나오는 몬스터가 다릅니다. 몬스터가 움직이는 소리와 진동을 따라가다가 음성 주문과 설치 도구로 몰아넣으면 포획할 수 있습니다.

잡은 몬스터와는 전투를 합니다. 가위, 바위, 보를 한 개에서 세 개까지 이어서 보여 주면 조합에 맞는 마법이 나갑니다. 마법은 모두 21가지입니다.

이기면 경험치와 골드, 재료, 제작법을 얻습니다. 제작대에서 소모품과 장비를 만들고, 상대 속성에 맞춰 장비를 바꿔 가며 단계별 보스에 도전합니다. 탐험에는 AP, 보스전에는 BP가 들고 10분에 하나씩 찹니다.

## 바로 해 보기

[Releases](https://github.com/jiheunyyy/GraduationProject/releases/latest)에서 시그널 헌터 APK를 받아 휴대폰에 설치하면 됩니다.

Android 14 이상, ARM64 기기에서 돌아갑니다. 탐험을 하려면 ARCore와 깊이 데이터를 지원하는 기기여야 합니다. 개발하는 동안에는 Galaxy S25 Ultra로 시험했습니다. iOS는 확인하지 않았습니다.

이전 단계의 빌드도 [`Releases/Android`](Releases/Android)에 남겨 두었습니다.

| 파일 | 내용 | 빌드한 날 |
|---|---|---|
| `MoleHunt.apk` | 먼저 만든 「두더지 몰이」 | 2026-11-27 |
| `Prototype_Integrated.apk` | 그 전 단계의 통합 프로토타입 | 2026-11-09 |

## 에디터에서 실행하기

휴대폰이 없어도 Unity 에디터에서 탐험까지 해 볼 수 있습니다. 손동작 인식에 쓰는 MediaPipe 패키지를 [Git LFS](https://git-lfs.com/)로 받기 때문에 Git LFS가 깔려 있어야 합니다.

```shell
git lfs install
git clone https://github.com/jiheunyyy/GraduationProject.git
cd GraduationProject
git lfs pull
```

1. Unity Hub에서 에디터 6000.6.4f1을 설치하고 받은 폴더를 프로젝트로 엽니다.
2. 처음 여는 데 시간이 좀 걸립니다. 다 열리면 상단 메뉴에서 Signal Hunter > Open Game을 고릅니다.
3. Play를 누르고 타이틀 화면을 클릭한 뒤, 홈에서 헌팅 > 탐험으로 들어갑니다.

에디터에서는 시험용 바닥이 대신 나옵니다. W/A/S/D로 움직이고, 마우스 오른쪽 버튼을 누른 채 끌면 시점이 돌아갑니다. Enter를 누르면 몰이가 시작됩니다. 손동작, 음성 인식, 진동은 휴대폰에서만 확인할 수 있습니다.

## APK 직접 빌드하기

Unity Hub에서 에디터를 설치할 때 Android Build Support, Android SDK & NDK Tools, OpenJDK를 같이 설치해야 합니다.

1. File > Build Profiles에서 Android로 전환합니다.
2. Edit > Project Settings > Player > Android > Publishing Settings에서 Custom Keystore를 끕니다. Play 스토어용 업로드 키는 저장소에 없어서, 끄면 Unity가 디버그 키로 서명합니다.
3. Signal Hunter > Build Android APK를 고릅니다. 결과물은 `Builds/Android/SignalHunter.apk`에 생깁니다.

## 사용한 기술

| 영역 | 사용한 것 |
|---|---|
| 엔진 | Unity 6000.6.4f1, Universal Render Pipeline 17.6 |
| AR | AR Foundation 6.6.2 (ARCore). 바닥 평면 인식, 깊이, 가림 처리 |
| 손동작 인식 | MediaPipeUnityPlugin 0.16.3의 Gesture Recognizer |
| 음성 인식 | Android 기기 안의 한국어 음성 인식 |
| 공간 음향 | Steam Audio |
| 저장 | JSON 파일 |

손동작과 음성은 모두 기기 안에서 처리합니다. 서버로 보내거나 저장하지 않습니다.

게임 규칙(몰이, 전투, 바닥 분류, 진행도)은 `ArHunt.Core` 어셈블리에 따로 모았습니다. 화면과 AR, 소리는 `ArHunt.Engine`이 맡고, 시그널 헌터만의 코드는 `SignalHunter`에 있습니다. 참조는 규칙, 엔진, 게임 순서의 한 방향으로만 걸었습니다. 자세한 내용은 [설계 개요](Docs/Architecture.md)에 적었습니다.

## 폴더 구성

```text
Assets/_Project/
  Games/SignalHunter/   시그널 헌터의 화면, 성장, 도감, 제작, 씬
  Games/MoleHunt/       먼저 만든 두더지 몰이의 씬과 데이터
  Engine/               두 게임이 같이 쓰는 AR, 몰이, 전투, 입력, 소리
  Tests/                테스트
Tools/                  검증과 에셋 설정 스크립트 (게임 빌드에는 들어가지 않음)
Docs/                   설계 문서와 개발 기록
ModelSources/           모델 원본과 출처 기록
Releases/Android/       이전 단계 APK
```

처음에는 「두더지 몰이」로 AR 몰이와 전투를 만들었습니다. 시그널 헌터는 거기에 성장, 도감, 제작, 보스 단계를 얹은 게임이라 두 게임이 `Engine`을 같이 씁니다.

코드를 읽는다면 [`SignalHunterApp.cs`](Assets/_Project/Games/SignalHunter/App/SignalHunterApp.cs)와 [`HuntSession.cs`](Assets/_Project/Engine/Scripts/App/HuntSession.cs)에서 시작하는 것이 편합니다. 앞의 것은 타이틀과 홈에서 탐험, 보스전으로 넘어가는 진입점이고, 뒤의 것은 필드와 입력, 전투, HUD를 잇는 세션입니다. 폴더별 설명은 [시그널 헌터](Assets/_Project/Games/SignalHunter/README.md), [엔진](Assets/_Project/Engine/README.md), [두더지 몰이](Assets/_Project/Games/MoleHunt/README.md), [Tools](Tools/README.md)의 README에 있습니다.

## 테스트

Play를 멈춘 상태에서 Window > General > Test Runner를 열고 EditMode 탭에서 실행합니다.

- `SignalCoreTests` 8개: 성장, 제작, 장비 같은 게임 규칙과 데이터 검사
- `SignalRuntimeTests` 10개: 씬을 열고 Play에 들어가 진행도, 화면, 손 입력, 보스 부위를 검사

Unity CLI가 있으면 PowerShell에서도 돌릴 수 있습니다. 프로젝트를 에디터에 열어 둔 채로 실행합니다.

```powershell
.\Tools\Verification\RunVerification.ps1 -Suite SignalCore
.\Tools\Verification\RunVerification.ps1 -Suite SignalRuntime
```

결과는 `Logs/Verification`에 남습니다. 다른 검증 묶음은 [검증 진입점 목록](Tools/Verification/EntryPoints.md)에, 실기기 시험 기록은 [`Docs/Testing`](Docs/Testing)과 [`Docs/Archive`](Docs/Archive)에 있습니다.

## 문서

- [설계 개요](Docs/Architecture.md)
- [메인 화면과 성장 규칙](Docs/Design/Main-Screen.md)
- [몬스터 선택, 도감, 획득 경로](Docs/Design/Monster-Database.md)
- [일반 몬스터와 보스의 공통 전투](Docs/Design/Shared-Monster-Combat.md)
- [손동작 조합 마법 기획](Docs/Design/Attack-Magic-Design.md), [손동작 인식](Docs/Design/HandGestureIntegration.md)
- [UI 디자인 기준](Docs/Design/UI-Design-Guide.md)
- [전체 문서 목록](Docs/README.md)

## 에셋 출처

그림, 소리, 글꼴, 모델은 대부분 공개 라이선스로 배포된 것을 가져다 썼습니다. 출처 표기가 조건인 것은 게임 설정 화면에도 표시합니다.

<details>
<summary>전체 목록 보기</summary>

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

</details>

파일별 출처 주소와 고친 내용은 [시그널 헌터 에셋 기록](ModelSources/SignalHunter/README.md), [모델 원본 기록](ModelSources/README.md), [오브젝트 모델 기록](ModelSources/오브젝트/README.md)에 적어 두었습니다. 내려받은 원본 압축 파일은 저장소에 넣지 않았습니다.

## AI 도구 사용

개발하면서 AI 코딩 도구(Claude Code, Codex)를 썼습니다. 코드 작성과 수정, 검증 스크립트, 문서 초안, 무료 에셋 조사에 썼고, 그렇게 만든 커밋에는 `Co-Authored-By` 표기가 남아 있습니다.

게임 기획과 단계마다의 결정, 실기기 시험은 제가 했습니다. 그 과정은 [`Docs/Archive`](Docs/Archive)에 단계별로 적어 두었습니다.
