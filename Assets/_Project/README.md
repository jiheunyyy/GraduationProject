# 프로젝트 코드와 에셋

이 프로젝트가 직접 만든 것은 모두 이 폴더 아래에 있습니다. 바깥의 `Assets/Plugins`, `Assets/XR`, `Assets/Settings` 등은 외부 플러그인과 Unity 설정입니다.

```text
Assets/_Project/
  Engine/               두 게임이 함께 쓰는 코드와 자원 (스크립트, 모델, 소리, 글꼴, 에디터 검증)
  Games/MoleHunt/       두더지 몰이의 씬, 설정, 아이콘, APK 빌드
  Games/SignalHunter/   시그널 헌터의 화면, 설정, 자원, APK 빌드
```

- [`Engine/README.md`](Engine/README.md): 폴더별 역할과 클래스가 맡은 일
- [`Games/SignalHunter/README.md`](Games/SignalHunter/README.md): 시그널 헌터의 코드, 데이터, 저장, 빌드
- [`Games/MoleHunt/README.md`](Games/MoleHunt/README.md): 두더지 몰이
- [설계 개요](../../Docs/Architecture.md): 전체 구조와 그렇게 나눈 이유

게임 폴더는 엔진을 참조하고, 엔진은 게임 폴더를 참조하지 않습니다. 개발용 도구는 프로젝트 루트의 `Tools/`에 있습니다.

Unity가 각 에셋과 폴더의 `.meta` 파일을 만듭니다. 씬과 데이터가 스크립트를 찾는 열쇠(GUID)가 여기 들어 있으므로 `.meta`도 함께 버전 관리합니다. APK, 빌드 리포트, 진단 로그와 화면 캡처는 프로젝트 루트의 `Builds`와 `Logs` 아래에 생기며 Git에는 넣지 않습니다.
