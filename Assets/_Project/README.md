# AR 두더지 덫 사냥

```text
Assets/_Project/
  Prototype/   통합 프로토타입 (씬, 스크립트, 모델, 소리, 설정, 에디터 검증과 APK 빌드)
  Shared/      공용 UI 도우미, 글꼴, Android 진동 권한
```

자세한 내용은 `Prototype/README.md`를 참고하세요. 개발용 도구는 프로젝트 루트 `AgentScripts/`에 있습니다.

트랙 A(PC 시연)와 트랙 B(AR 소리 시연)는 통합 프로토타입으로 합쳐졌고 2026-10-22에 삭제했습니다. 프로토타입이 쓰던 두더지, 굴, 덫 모델과 `BurrowCharacterMotion`, `BurrowSoilMotion`은 `Prototype/`으로 옮겼습니다.

추가 의존성은 `Assets/Plugins/SteamAudio`이며, 앱에 포함할 라이선스 고지는 `Assets/StreamingAssets/ThirdParty/SteamAudio/`에 있습니다.

Unity가 각 에셋과 폴더의 `.meta` 파일도 생성합니다. `.meta`도 함께 버전 관리하세요. APK, 빌드 리포트, 진단 로그와 화면 캡처는 `Builds`/`Logs` 아래에 있으며 `.gitignore` 대상입니다.
