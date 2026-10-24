# 졸업프로젝트 에이전트 인계 — 2026-10-25

## 인수 범위와 기준

프로젝트 위치는 `C:\GraduationProject`, 브랜치는 `feature/prototype-voice-cozy-ui`, 확인 기준 커밋은 `bcd58c7`이다. 인계 작업 전 Git 작업 트리는 깨끗했다. 이번 작업은 소스·설정·기존 기록을 읽고 인계하는 범위이며, 게임 코드 수정, Unity 실행, 테스트 재실행, APK 빌드·설치·실기기 검증은 하지 않았다.

기존 `README.md`, Stage별 보고서, `Claude-ReviewHandoff.md`, `Integration-Report.md`에는 당시 동작과 검증 결과가 남아 있다. 최신 코드 및 `PrototypeSettings.asset`을 우선한다. 특히 발 구르기/뒷면 두드리기 입력, 자동 장애물 등록 ON, 스캔 경로 관측률 90%, 고정 터널 기본 사용 등의 과거 설명을 현재 사양으로 인용하지 않는다.

## 프로젝트 목적과 플레이

Android 휴대폰으로 실제 바닥을 스캔하고, 땅속 두더지를 소리와 진동으로 추적해 덫 굴로 몰아넣는 AR 게임이다. 일반 플레이에서는 지하 두더지 위치와 이동 경로를 숨긴다. 플레이어의 음성과 배치한 장애물로 두더지 행동을 유도하며, 다른 굴로 나온 두더지는 제한된 빛 사용으로 다시 땅속에 돌려보낼 수 있다.

폰의 흐름은 안내 → 바닥 스캔 → `결정`으로 배치 확정 → 음성 단어/문구 등록 및 확정 → 준비 화면의 시작 → 10초간 덫·시작 굴 확인 → 추적/몰이 → 성공 또는 실패 결과다. 스캔 조건을 채웠다고 자동 시작하지 않는다. `PrototypeBootstrap.StartRound()`는 폰에서 추적 상태, 음성 등록, 스캔 확정, 플레이 영역 준비를 검사한다. 진단 화면(`PhoneTestHud`, `DepthTestPanel`, `FloorScanPanel`)의 시작 버튼도 같은 메서드를 거치므로 이 검사를 우회하지 않는다.

음성은 Android 음성 인식 결과에서 등록 문구와의 유사도를 검사한다. 등록 후보를 `결정`해야 사용되며 이전 문구는 PlayerPrefs에 보관된다. 인정된 발화는 플레이어의 바닥 위치에서 놀람 이벤트를 발생시킨다. 내부 이벤트명 `Stomp`와 설정명 `stompRange`는 남아 있지만 현재 폰 입력 클래스는 `PhoneVoiceInput`이다. 음성 인식 성공과 게임 내 놀람 성공은 거리·상태 조건 때문에 다를 수 있다.

장애물 자동 등록은 기본 OFF다. 사용자가 물건을 놓고 등록하는 흐름을 기준으로 검증한다. 고정 터널망도 기본 OFF이며 스캔된 바닥에서 이동한다. 빛은 두더지가 덫 아닌 굴에서 기다리는 `AwaitingLight` 단계에만 소비할 수 있다.

## 환경과 코드 위치

- Unity `6000.6.4f1`, URP `17.6.0`, AR Foundation/ARCore `6.6.2`, Steam Audio.
- 앱 표시 이름은 `두더지 몰이`. Android 최소 API는 34, 대상 SDK 설정값은 0(자동 선택)이므로 과거 문서의 대상 API 36을 현재 고정값으로 보지 않는다.
- Android 패키지 ID는 `com.graduationproject.molehunt.prototype`, 버전은 `1.0.0`이다. Standalone ID는 템플릿 값(`com.unity.template.ar-mobile`)이 그대로지만 Android 빌드에는 영향이 없다. (Claude 검토 추가)
- 진입 씬: `Assets/_Project/Prototype/Scenes/Prototype_Main.unity`.
- 단일 조정 에셋: `Assets/_Project/Prototype/Settings/PrototypeSettings.asset`.
- 연결/생명주기: `Assets/_Project/Prototype/Scripts/PrototypeBootstrap.cs`.
- `Scripts/Core/`: `HuntRound`(라운드·빛·결과), `HuntSimulation`(두더지 행동), `HuntNavigation`(경로), `FloorGrid`/`HoleLayout`(바닥·굴), `KeywordSpotter`(문구 판정), 깊이·재질·진동 규칙.
- `Scripts/Input/`: `ArFloorScanner`, `ArInputAdapter`, `PhoneVoiceInput`, `AndroidKeywordListener`, `PhoneDepthInput`, PC 입력/가상 바닥.
- `Scripts/Output/`: 단계별 HUD, 보드·모델 표시, 오디오, 진동, 손전등과 진단 화면.
- `Editor/`: 규칙/통합 검증과 `PrototypeAndroidBuild`.
- `Assets/_Project/Shared/Editor/AndroidPermissions.cs`: Android 마이크·진동 권한 선언.
- `AgentScripts/README.md`: 개발 도구, 기존 검증/빌드 실행법. Unity를 제어할 때에는 저장소의 해당 Unity 스킬을 먼저 읽는다.

Track A/B 시연은 삭제되어 통합 Prototype만 유지한다. Unity 에셋 변경 시 `.meta`를 함께 관리한다. APK·로그 등은 Git 제외 산출물이다.

## 현재 설정값

| 항목 | 값 |
| --- | --- |
| 최소 / 권장 / 최대 스캔 면적 | 3 / 12 / 18㎡ |
| 경로 관측률 조건 | 0.8 |
| 고정 플레이 원 / 터널망 | 제거됨(아래 '잔존 필드' 참고) / `useTunnelNetwork: 0` |
| 시작 확인 시간 / 모바일 목표 | 10초 / 30fps |
| 일반 / 숨 찬 이동 속도 | 0.1 / 0.2m/s |
| 자연 숨 감소 기준 시간 | 100초 |
| 놀람 숨 감소 / 숨 참 기준 / 덫 포획 기준 | 20%p / 25% / 50% |
| 놀람 정지 / 거리 | 2.5초 / 0.8m |
| 음성 유사도 | 0.6 |
| 자동 장애물 등록 / 장애물 반경 | OFF / 0.3m |
| 빛 횟수 / 대기 / 거리 | 2회 / 5초 / 2m |
| 빛 만회 후 숨 | 60%로 설정 |

빛 거리 판정은 `HuntRound.CanHitLight()`에서 3D 거리와 화면 중앙 영역을 검사한다. 과거 인계문의 '3D/수평 거리 미정'은 현재 구현 설명으로 사용하지 않는다. 설정 에셋에 남은 과거 입력 필드 자체를 지원 기능으로 해석하지 않는다.

### 설정 에셋의 잔존 필드 (Claude 검토 추가)

`PrototypeSettings.asset`에는 `PrototypeSettings.cs`에서 이미 삭제된 필드가 직렬화 데이터로 남아 있다. 코드가 읽지 않으므로 값을 바꿔도 동작이 바뀌지 않으며, Unity가 에셋을 다시 저장하면 사라진다.

- 플레이 원: `playAreaRadius`
- 발 구르기/뒷면 두드리기 입력: `inputMode`, `stompSensitivity`, `stompRequiredImpacts`, `consecutiveInputSeconds`, `motionEvidenceSeconds`, `ambientWindowSeconds`, `sensorWarmupSeconds`, `minimumImpactRms`, `impactNoiseRatio`, `motionThresholdG`, `stompMotionConfirmedImpacts`, `motionBaselineSeconds`, `motionThresholdDiscount`, `minimumImpactSeconds`, `maximumImpactSeconds`, `impactQuietSeconds`, `impactCooldownSeconds`, `backTapThresholdG`, `backTapMaximumSeconds`, `backTapAxisRatio`
- 장애물 소리 샘플링: `obstacleSoundSampleInterval`, `obstacleSoundPrioritySeconds`

`stompRange`는 아직 쓰이는 필드다(음성 놀람 거리 0.8m).

### 기기에 남는 설정 (Claude 검토 추가)

폰 설정 카드의 `소리`, `진동`, `고정 시드`, `터널망` 토글은 PlayerPrefs(`MoleHunt.SoundOn`, `MoleHunt.HapticsOn`, `MoleHunt.FixedSeed`, `MoleHunt.TunnelNetwork`)에 저장된다. 저장값이 있으면 에셋 기본값보다 우선한다(`PrototypeFlowHud.cs:39-40`, `PrototypeBootstrap.cs:44,52`). 이전 테스트에서 터널망을 켰던 폰은 에셋이 OFF여도 계속 터널망으로 동작한다. 등록 음성 문구도 같은 방식으로 남는다. 기본값으로 검증하려면 설정 카드에서 직접 끄거나 앱 데이터를 지운 뒤 시작한다.

## 최근 변경

- `51cc28c`: Track A/B 제거, 통합 프로토타입 중심으로 정리.
- `249a916`: 음성 전용 놀람 입력, 플레이 원 제거, 도망 목적지 동률 처리 수정.
- `3856f68`, `5566672`: 미사용 템플릿 정리, 컴파일 경고 정리, 앱 식별 설정 고정.
- `ea44c54`: ARCore 바닥 높이 변화로 스캔이 멈추는 문제 수정. 관측 칸을 보존하면서 ±15cm 범위의 수직 보정, 더 낮은 평면에는 높이가 1초 안정된 뒤 앵커 재부착.
- `bcd58c7`: Unity Microphone 호출 제거 후 빠졌던 `RECORD_AUDIO` 권한을 명시하여 음성 등록 권한 요청을 보완.

## 산출물과 검증 한계

`Builds/Android/Prototype_Integrated.apk`가 존재하며 파일 표시 시간은 2026-10-22 04:36:06, 크기는 52,089,840 bytes다. 이 정보만으로 현재 HEAD와 바이너리의 일치나 실기기 통과를 보장하지 않는다. 과거 보고서의 APK 해시·크기 및 테스트 통과 수는 해당 시점의 기록이다.

(Claude 검토 추가) APK 시각은 `bcd58c7` 커밋(2026-10-22 04:35:31) 35초 뒤이고, 같은 폴더의 `Prototype_Integrated-build.txt`는 `Succeeded: errors=0`이다. 따라서 `bcd58c7`에서 빌드했을 가능성이 높지만, 빌드 당시 작업 트리 상태 기록이 없어 확정할 수는 없다. 같은 폴더의 다른 파일은 다음과 같다.

- `Prototype_Integrated.zip`(10-22 09:28): 같은 APK 하나만 압축한 전달용 파일.
- `TrackB_ARSound.apk`, `build-result.txt`(10-08): 삭제된 Track B 시연의 옛 빌드. 설치하거나 검증 근거로 쓰지 않는다.
- `Prototype_Integrated_BackUpThisFolder_ButDontShipItWithYourGame`: IL2CPP 디버그 심볼 폴더. 배포하지 않는다.

이번 인계에서는 최신 소스의 단계 전환·음성 등록·빛 조건과 설정값을 읽어 교차확인했다. 실제 음성 인식률, 색 영상과 바닥 좌표 대응, 깊이 기반 장애물 윤곽/등록, 손전등·진동 동작, 장시간 스캔과 방 이동 후 추적 안정성은 이번에 재검증하지 않았다. 과거 미해결 목록도 현재 코드와 재현 결과로 다시 분류해야 한다.

## 다음 담당자의 시작 순서

1. Git 상태와 위 씬·설정을 확인하고(이 인계 문서는 작성 시점에 아직 커밋되지 않았다) 사용자가 원하는 후속 작업 범위를 받는다. 인계만으로 새 기능을 임의 구현하지 않는다.
2. 최신 빌드 출처를 확인하거나 필요 시 재빌드한 뒤, 실제 Android에서 마이크 권한 → 음성 후보 등록/확정 → 게임 중 인식 및 거리 조건을 검사한다.
3. 바닥 높이가 변하던 환경에서 스캔 면적 증가, 관측 보존, 낮은 평면 전환을 회귀 확인한다. 최신 스캔 수정의 성공 여부는 실기기 로그와 함께 기록한다.
4. 현재 수동 장애물 정책을 기준으로 등록/거절/경로 변경을 확인하고, 색 좌표·재질별 소리·거리 진동·빛 만회·추적 재개를 순서대로 점검한다. `Final-PhoneTest.md`는 최신 사양에 맞춰 해석한다.
5. 결함을 수정하면 `Editor/`의 관련 Verification을 실행하고 실행 시각·커밋·검사 결과·폰 모델·APK 출처를 새 기록에 남긴다. 기존 통과 수를 재사용하지 않는다.

인계받은 에이전트는 요약과 주요 구현을 확인했으며, 현재 인수 범위는 현황 정리와 문서화까지다.
