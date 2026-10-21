# Shared

통합 프로토타입이 함께 쓰는 공용 코드입니다. 트랙 A/B 시연용 파일은 2026-10-22에 삭제했습니다.

- `Scripts/DemoGui.cs`: 해상도에 맞게 크기를 조절하는 UI 도우미입니다. `Resources/Fonts`의 Noto Sans CJK KR 글꼴을 함께 배포하며, 글꼴의 SIL Open Font License는 같은 폴더의 LICENSE.txt에 보관합니다.
- `Editor/AndroidPermissions.cs`: Android 빌드 시 매니페스트에 진동(`VIBRATE`)과 마이크(`RECORD_AUDIO`) 권한을 추가합니다. 음성 인식은 Unity Microphone API를 쓰지 않아 Unity가 마이크 권한을 자동으로 넣지 않습니다.

공간 기준은 Unity 1유닛 = 1m입니다.

## HRTF 의존성

Valve 공식 [Steam Audio 4.8.1](https://github.com/ValveSoftware/steam-audio/releases/tag/v4.8.1)의 Unity 통합 패키지를 `Assets/Plugins/SteamAudio`에 가져왔습니다. 라이선스 고지는 배포 패키지에 포함된 파일을 유지합니다. Project Settings > Audio > Spatializer Plugin은 `Steam Audio Spatializer`입니다.
