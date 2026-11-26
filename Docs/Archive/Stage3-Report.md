# 3단계 완료 기록 — 2026-10-14

## 구현

PC 한 판: 준비 조건 검사 → 시작 버튼 → 굴·덫 3초 확인 → 플레이 → 굴 등장 → 성공 또는 빛 대기 → 만회/실패 → 결과.
사용자 결정에 따라 빛 성공 시 숨을 60%로 설정한다. 판정은 누른 순간의 실제 카메라 투영과 굴까지의 3D 거리로 한다.
결과에는 확인 시간을 제외한 플레이 경과 시간, 발 구르기 횟수, 승인된 물건 수, 소비한 빛 횟수가 남는다.
실제 폰 손전등은 5단계에서 검증한다. 이번 단계는 PC이며 APK는 만들지 않았다.

## 변경 파일

모두 `Assets/_Project/Prototype` 아래이고 대응 `.meta`를 포함한다.

신규:

- `Scripts/Core/HuntRound.cs`: 한 판 상태, 준비/확인/등장/대기/만회/결과, 빛 판정, 결과 스냅샷.
- `Editor/RoundVerification.cs`: 한 판 규칙과 실제 PC 카메라·버튼·진행 검사.
- `Documentation/Stage3-Ready.png`, `Stage3-Light.png`, `Stage3-Result.png`: 실제 Play 화면 확인.
- `Documentation/Stage3-Report.md`: 이 기록.

수정:

- `Scripts/Core/HuntSimulation.cs`: 빛 만회 후 숨·행동 복귀.
- `Scripts/Core/PrototypeInput.cs`: 입력 당시 카메라 투영 행렬.
- `Scripts/Input/DesktopInputAdapter.cs`, `ArInputAdapter.cs`: 같은 카메라 입력 데이터 공급.
- `Scripts/PrototypeBootstrap.cs`: 새 판 준비, 시작, 공통 한 판 진행과 출력 연결.
- `Scripts/PrototypeSettings.cs`, `Settings/PrototypeSettings.asset`: 한 판 설정 연결, 등장/퇴장 시간과 UI 효과음 슬롯.
- `Scripts/Output/PrototypeBoardView.cs`: 확인 중 굴 표시, 등장/퇴장, 초기화 시 표시 정리.
- `Scripts/Output/PrototypeHud.cs`: 준비·확인·중앙 빛 판정 틀·결과·통계·버튼.
- `Scripts/Output/PrototypeAudioOutput.cs`: 한 판 상태에 따른 이동음과 2D 임시 효과음.
- `Editor/BehaviourVerification.cs`, `PrototypeVerification.cs`: 한 판 시작 절차에 맞춘 기존 Live 검사.
- `README.md`, `Audio/README.md`: PC 테스트 순서와 음원 교체 방법.

기존 트랙 A·B, 공용 파일과 프로젝트 설정은 변경하지 않았다. 커밋·푸시는 하지 않았다.

## 검증 결과

Unity 6000.6.4f1에서 수행했다.

| 검사 | 결과 |
|---|---|
| 기초 격자·좌표·공통 입력 | 18개 통과 |
| 기존 두더지 행동·경로 | 42개 통과 |
| 한 판·빛·결과 | 25개 통과 |
| 씬 연결 | 7개 통과 |
| 실제 Play 준비·확인·실패 | 4개 통과 |
| 실제 PC 카메라·빛 버튼·60% 복귀 | 3개 통과 |
| C# 컴파일 / 최종 Console | 오류 없음 |

총 99개 검사 항목이 통과했다. 무입력 실패와 몰이 성공, 빛 빗나감/성공, 마지막 빛 소진, 시작 전 입력 제외, 종료 후 통계 고정, 프레임 시간 분할을 확인했다.
준비·빛 만회·결과 화면을 캡처해 한국어 표시와 버튼 배치를 확인했다.
빛 화면 검사를 위해 Editor 전용 도구가 시간을 일시정지하고 카메라를 맞췄으며, 검증 후 시간 배율을 복구하고 Play를 종료했다.

실제 이어폰 방향감과 키보드/마우스 사용감은 사용자 확인 대상이다. 사용자 테스트는 상위 README의 무입력 실패·몰이 성공·빛 만회 순서를 따른다.

## 다음 단계

4단계 추천: **아스트라 + 미디엄**. 주변 소음 적응형 발 구르기, 흔들림 보조, 뒷면 톡톡, 신호 디버그와 폰 테스트를 연결한다.
맨바닥/카펫/약한 발 구르기 및 말소리/박수/문 닫기 등의 오인식 확인, 옆 방 이동 후 굴 표시 정렬 확인 체크리스트를 제공한다.
폰 테스트 결과를 받은 뒤 기본 입력 방식과 민감도를 사용자에게 확인한다.
