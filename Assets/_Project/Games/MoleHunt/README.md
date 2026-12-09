# 두더지 몰이

먼저 만든 게임입니다. 방 바닥을 스캔해 만든 필드에서 땅속의 두더지를 소리와 진동으로 찾고, 덫이 놓인 굴로 몰아 잡습니다. AR 몰이와 전투는 이 게임에서 완성했고, 시그널 헌터는 같은 플레이 위에 메뉴·성장·도감·제작을 얹은 게임입니다.

졸업소논문용으로 이전 게임을 보존합니다. 바이옴 네 개와 기본 두더지·보스 프로필은 [시그널 헌터 원본](../SignalHunter/Settings)을 참조하고, 별도 튜닝이 있는 설정과 씬·아이콘은 이 폴더에 둡니다. 플레이 코드와 모델·소리는 [`../../Engine`](../../Engine/README.md)에 있고 두 게임이 함께 씁니다.

| 위치 | 내용 |
|---|---|
| `Scenes/MoleHunt_Main.unity` | 실행 씬 |
| `Settings/GameSettings.asset` | 이 게임의 설정이 시작되는 곳. 아래 폴더의 데이터가 여기에 연결됩니다 |
| `Settings/MoleHuntIdentity.asset` | 게임 이름, 저장 폴더, 설정 키, Android 패키지 |
| `Settings/Monsters`, `Spells`, `Items`, `Quests`, `Objects`, `Input` | 몰이 대상과 보스, 마법, 아이템, 퀘스트, 터치 오브젝트, 손 인식 설정 |
| `Icon` | 앱 아이콘 |
| `Editor` | 씬을 처음 만든 도구(`MoleHuntSceneSetup`)와 APK 빌드(`MoleHuntAndroidBuild`) |

## 따로 가진 화면이 없는 이유

시그널 헌터는 `SignalHunterApp`이라는 자기 프런트엔드를 엔진에 끼워 넣습니다. 두더지 몰이는 아무것도 끼워 넣지 않습니다. 엔진은 프런트엔드가 없으면 자기가 가진 기본 첫 화면·전투 화면·결과 화면을 그리는데, 그 기본 화면이 곧 이 게임의 화면입니다. 그래서 이 폴더에는 실행 코드가 없고 씬과 데이터만 있습니다.

## 실행과 빌드

- Unity에서 `Scenes/MoleHunt_Main.unity`를 열고 Play를 누릅니다.
- APK는 메뉴 `Mole Hunt/Build Android APK`로 만듭니다. 결과는 `Builds/Android/MoleHunt.apk`입니다.

## 바꾸지 않은 이름

2026년 11월의 코드 정리에서 "Prototype"이라는 이름을 대부분 걷어 냈지만, 아래는 일부러 그대로 두었습니다. 바꾸면 이미 설치된 앱의 저장과 새 버전이 이어지지 않기 때문입니다.

- 저장 폴더 `persistentDataPath/MoleHunt`와 설정 키 `MoleHunt.*`
- Android 패키지 `com.graduationproject.molehunt.prototype`

이 값들은 `Settings/MoleHuntIdentity.asset`에 있고, 씬의 `HuntSession`이 이 에셋을 가리킵니다. 엔진 코드에 남은 두더지 시절 이름은 음성 인식 Java 플러그인의 패키지(`com.molehunt.voice`) 하나입니다.

두 게임의 저장 위치와 키를 나란히 놓은 표는 [시그널 헌터 README의 "저장"](../SignalHunter/README.md#저장)에 있습니다.
