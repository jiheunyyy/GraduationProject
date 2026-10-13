# 4단계 기록 — 2026-10-14

## 구현 범위

- 마이크 RMS를 10ms 구간으로 읽고 최근 소음의 지수 이동 평균(기본 3초), 상대 크기, 짧은 지속시간으로 충격 후보를 판단한다. 초기 1초는 소음 측정이다. 특정 주파수로 발소리를 구분한다는 가정을 하지 않는다.
- 가속도 이벤트를 요청 주기 100Hz로 처리한다. 실제 주기는 기기가 결정한다. 중력 성분의 저역통과 추정을 빼고 순간 흔들림을 사용한다. 마이크 후보 앞뒤 0.15초 흔들림이 있으면 기본 소리 기준의 65%까지 인정한다. 흔들림 없이도 충분히 큰 충격음은 인정한다.
- 기본 발 구르기는 2번, 0.5초 이내. 1번 조건 선택 가능. 연속 긴 소리와 너무 빠른 중복 충격을 제외한다. 폰 z축 방향의 짧은 가속도 두 번을 뒷면 톡톡 후보로 인정한다. 실제 뒷면 접촉을 감지하는 전용 센서가 아니므로 유사 움직임의 오인식 가능성을 폰에서 검증해야 한다.
- 게임 로직은 바꾸지 않고 `PrototypeInputKind.Stomp` 및 `Microphone`/`BackTap` 출처로 전달한다. 입력 위치는 폰의 게임판 기준 바닥 투영 위치다. 인식 수와 게임 전달 수/놀람 수를 구분한다.
- 마이크 시작/중지, 권한 요청/거부 안내, 백그라운드 전환 시 마이크 정지와 복귀, 지연·추적 상태 변화 시 오래된 입력 묶음 폐기를 처리한다. 녹음 파일을 저장하지 않는다.
- 가로 화면에 입력 방식/민감도/1·2회 선택과 실시간 수치를 표시한다. 초기에는 센서만 시험하며 게임 시간을 멈춘다. 입력 방식과 민감도 변경은 새 시험으로 간주해 횟수를 초기화한다. 앱 재시작 시 Inspector 값으로 돌아간다.
- 실제 AR 바닥에 기준점을 배치한 뒤 합성 3×3m 판과 굴을 표시한다. 실제 스캔 면적은 아니며 8단계 관측 격자 구현을 대체하지 않는다. 추적 상실 중 표시/게임을 멈추고 같은 기준점의 추적 복귀를 따른다.
- Android 전용 테스트 UI를 사용하며 기존 PC 키보드/마우스 한 판은 유지한다.

## 파일

신규(대응 `.meta` 포함):

- `Scripts/Core/ImpactDetector.cs`: 장치와 독립적인 판정·타이밍·설정 스냅샷.
- `Scripts/Input/PhoneImpactInput.cs`: 마이크 권한/순환 버퍼, 가속도 이벤트, 수명 관리, 공통 게임 입력 연결.
- `Scripts/Output/PhoneTestHud.cs`: 휴대폰 센서/AR 시험 화면.
- `Editor/ImpactVerification.cs`: 센서 규칙 및 실제 Play 전달 검사, UI 미리보기.
- `Editor/PrototypeAndroidBuild.cs`: 프로토타입 씬만 포함하는 APK 빌드. 앱 ID `com.graduationproject.molehunt.prototype`. 기존 Android 빌드 메뉴의 Activity 우회 방식을 가져오되 빌드 후 프로젝트 설정 복원.
- `Documentation/Stage4-PhoneTest.md`: 설치, 반복 인식/오인식 시험, 옆 방 왕복 체크리스트와 결과 양식.
- `Documentation/Stage4-PhonePreview.png`: Editor에서 렌더링한 폰 UI 미리보기. 실제 폰/AR 촬영 결과는 아니다.
- `Documentation/Stage4-Report.md`: 이 기록.

수정:

- `Scripts/PrototypeSettings.cs`, `Settings/PrototypeSettings.asset`: 센서 기준을 한 설정 파일에 모음.
- `Scripts/PrototypeBootstrap.cs`: 센서 수명, Android 시험판, 정지/진행과 추적 연결.
- `README.md`: 현 단계 및 폰 시험 안내.

## 검증

Unity 6000.6.4f1 / Input System 1.20.0. 설치된 패키지의 센서 이벤트 API와 Android의 g 단위 변환을 소스에서 확인했다.

| 검사 | 통과 |
|---|---:|
| 센서 규칙: 횟수·만료·소음·약한 충격과 움직임·긴 신호 제외 | 19 |
| 기존 기초 격자/입력 | 18 |
| 기존 두더지 경로/행동 | 42 |
| 기존 한 판/빛/결과 | 25 |
| 씬 참조 | 7 |
| 실제 Play 준비/확인/이동/실패 | 4 |
| 실제 Play 센서만 시험/공통 이벤트 전달/중복 방지/전환 | 5 |
| 합계 | 120 |

Play 공통 입력 검사는 합성 센서 특징을 주입했다. 물리 센서 인식률을 의미하지 않는다. 컴파일 오류와 Play 검증 시 Console 오류는 없었다. 폰 UI 캡처에서 한국어 문구와 버튼 배치를 확인했다. USB 연결 Android 기기는 없었다.

Android 빌드는 성공했고 BuildReport의 오류는 0개다. APK는 `Builds/Android/Prototype_Stage4.apk`, 실제 파일 크기 52,491,058바이트(약 50.1MiB)다.
`aapt dump badging`으로 앱 ID, ARM64, minSdk 34, targetSdk 36, CAMERA/RECORD_AUDIO 권한을 확인했다. 기존 프로젝트 설정에 따라 ARCore와 Depth 지원 기기를 요구한다. 입력 감지 자체는 Depth 데이터를 사용하지 않는다.
`apksigner verify --verbose`로 APK v2 서명이 유효함을 확인했다. SHA-256: `74096DC6E6A8B3F46658FF3192C66484810CA93E553DFCB243B806DDF6501F13`.
빌드 후 PC(StandaloneWindows64) 대상으로 복원하고 Play를 종료했다. Unity 빌드가 자동 변경한 공용 렌더링/프로젝트 설정도 원래대로 복원했다. 최종 소스 변경은 `Assets/_Project/Prototype`에만 있으며 기존 Track A/B와 공용 파일은 변경하지 않았다. Git 커밋·푸시는 하지 않았다.

## 다음 단계

먼저 사용자 폰에서 체크리스트를 수행한다. 결과를 받은 뒤 기본 입력 방식, 민감도, 1회/2회 조건을 사용자에게 물어 확정한다.
5단계 추천은 **아스트라 + 미디엄**. AR 실행 중 실제 손전등을 켤 수 있는지 테스트 빌드로 검증하고 사용자 결과에 따라 실제 손전등/화면 효과를 결정한다. 이번 작업에서 5단계는 진행하지 않는다.
