# AR 몬스터 추적·전투 프로토타입

새 게임 **들어라! AR 시그널 헌터 / Listen Up! AR Signal Hunter**는 `codex/signal-hunter` 브랜치의 `Assets/_Project/Games/SignalHunter/Scenes/SignalHunter_Main.unity`에서 실행합니다.
기존 두더지 몰이는 `feature/prototype-voice-cozy-ui` 브랜치에 보존하며 실행 씬은 `Assets/_Project/Prototype/Scenes/Prototype_Main.unity`입니다.
일반몹은 몰이·포획 후 반격 없는 마법 전투로 이어지고, 보스전은 별도 모델·공격 패턴을 사용합니다.

| 폴더 | 용도 |
|---|---|
| `Assets/_Project/Prototype` | 실제 게임 코드·씬·모델·설정 |
| `Assets/_Project/Games/SignalHunter` | 새 게임 화면·성장·도감·전용 데이터·씬·빌드 |
| `Assets/_Project/Shared` | 공용 글꼴·UI·플랫폼 지원 |
| `Assets/Plugins`, `Assets/XR`, `Assets/XRI`, `Assets/Settings` | 외부 플러그인과 Unity 설정 |
| `Packages` | 패키지 목록과 로컬 MediaPipe 패키지 |
| `ProjectSettings` | Unity 프로젝트 설정 |
| `AgentScripts` | 명시적으로 실행하는 개발·검증 도구 |
| `Docs/Prototype` | 현재 설계, 검증 안내, 과거 개발 기록 |
| `ModelSources` | 모델·텍스처·음원 원본 및 라이선스 |
| `Builds`, `Logs` | 생성된 빌드·캡처·진단 로그, Git 제외 |
| `Library`, `Temp`, `.utmp`, `UserSettings` | 캐시·임시 파일·로컬 설정, Git 제외 |

- [게임 코드 안내](Assets/_Project/Prototype/README.md)
- [시그널 헌터 제품 분리·빌드](Assets/_Project/Games/SignalHunter/README.md)
- [문서 목록](Docs/Prototype/README.md)
- [개발 도구](AgentScripts/README.md)
- [폴더 정리 기록](Docs/Prototype/Folder-Organization.md)

Unity 에셋은 `.meta`와 함께 관리합니다. `Resources`의 상대 경로, `Editor`의 컴파일 범위, `Core`의 어셈블리 경계를 유지하세요. 빌드와 실기기 테스트는 별도로 진행합니다.
