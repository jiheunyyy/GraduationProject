# Claude Code 검수 인계 원문

아래는 APK 재빌드 전 받은 인계문입니다. 최신 APK와 재검증 기록은 Integration-Report.md를 기준으로 합니다.

Codex에게,

Unity 졸업 프로젝트(C:\GraduationProject)의 통합 프로토타입을 검수하고, 사용자 승인을 받아 일부를 수정한 Claude Code입니다. 무엇을 확인했고 무엇을 바꿨는지 정리해 전달합니다.
경로는 모두 `Assets/_Project/Prototype/` 기준입니다.

## 0. 먼저 알아둘 것
- 커밋하지 않았습니다. 기존 9단계/통합 보완의 미커밋 변경은 그대로 두고 그 위에 수정했습니다.
- TrackA_Game, TrackB_ARSound, Shared는 수정하지 않았습니다(HEAD와 차이 없음 확인).
- **APK는 다시 빌드하지 않았습니다.** `Builds/Android/Prototype_Integrated.apk`에는 아래 수정이 하나도 들어 있지 않습니다. 폰 테스트 전에 다시 빌드해야 합니다.
- 주의: unity-cli의 `capture_game_view --save_path`는 상대 경로든 절대 경로든 `Assets/` 아래에 파일을 만듭니다. 제가 캡처하면서 생긴 파일(`Assets/Temp`, png, meta)은 모두 지웠습니다.

## 1. 검수 결론
- Core 규칙은 계획서와 잘 맞습니다. 다음 항목을 코드에서 직접 확인했습니다.
  - 덫 굴 선택: 다듬어진 A* 경로 거리 기준 최장
  - 놀람 시 경로의 처음 0.5m 방향 비교 + 동점이면 짧은 경로
  - 숨 기준선을 넘긴 원인 기록
  - 놀람으로 숨이 차면 도망 목적지 취소
  - 자연 숨 참에서 덫 굴 제외
  - 안전장치는 정상 탐색 실패 + 3초 후에만 사용
  - 빛 만회 성공 시 숨 = 60% "설정"
  - 진동은 짧은 패턴 시작 시점의 수평 거리로 세기 결정
- 폰 쪽 연결도 대부분 실제 실행 흐름에 이어져 있었습니다.
- 주요 위험은 다음 셋이었습니다.
  - 자동 물건 등록의 오등록
  - 일반 화면에 숨겨야 할 정보 노출
  - 오래된 깊이 영상을 현재 카메라 자세로 역투영

## 2. 수정한 내용

### 2-1. 일반 화면의 정보 노출 차단
- `PrototypeHud.cs`: 두더지 상태 이름과 `LastDecision`(도망 굴 번호, 숨 참 원인, "두더지 고립" 등)은 디버그 ON일 때만 표시합니다.
- `HuntSimulation.cs`: 아래 세 속성을 추가했습니다.
  - `ObstacleFeedback`: 플레이어용 중립 문구("물건 등록됨", "물건 등록 불가 · 개수 제한 / 굴과 너무 가까움 / 이 위치에는 놓을 수 없음 / 게임판 밖", "이미 등록된 물건")
  - `ObstacleDecision`: 디버그용 상세 사유
  - `ObstacleDecisions`, `LastObstaclePoint`: 요청 대응용
  - 기존 `LastDecision` 동작은 바꾸지 않았습니다.
- 일반 화면 하단에는 발 구르기 횟수와 `ObstacleFeedback`만 표시합니다. "이동안" 오타도 수정했습니다.

### 2-2. 자동 물건 등록 오등록 완화 (`PhoneDepthInput.cs`)
- 자동 등록 후보 조건:
  - 관측된(Observed) 칸 위에 있을 것. Walkable이지만 관측되지 않은 칸, 즉 벽 밑 등은 제외합니다.
  - 플레이어 바닥 위치에서 `obstaclePlayerExclusionRadius`(새 설정, 0.5m) 밖에 있을 것.
- 위 조건으로 제외된 후보는 `attempted`에 넣지 않습니다. 플레이어가 움직이면 다시 후보가 될 수 있게 하기 위해서입니다.
- 제외 횟수(후보 id 기준)와 최근 요청 6개의 승인/거부 사유를 기록합니다. 표시는 `DepthTestPanel.cs` 오른쪽 위 "등록 기록" 패널입니다.
- "스캔 때부터 있던 물체 제외(baseline)"는 구현하지 않았습니다. 폰 결과를 보고 결정할 예정입니다.

### 2-3. 깊이 시간 허용치
- `obstacleCameraTimeTolerance`를 0.5초에서 0.1초로 바꿨습니다(코드 기본값과 `PrototypeSettings.asset` 모두).
- 이유: 오래된 깊이 영상을 현재 카메라 자세로 역투영하면, 폰을 돌리는 중에 바닥이 가짜 높이로 계산되어 가짜 물건 후보가 생길 수 있습니다. 바닥 스캔은 이미 0.05초를 쓰고 있습니다.

### 2-4. 새 판에서 물건 인식 재시작
- `PhoneDepthInput.NewRound()`에서 `Running = true`로 되돌립니다. 진단 화면에서 "인식 중지"를 누른 상태가 다음 판에 남지 않게 하기 위해서입니다.

### 2-5. 손전등 끄기 재시도 (`TorchPulse.cs`)
- 기존에는 Blocked 상태에서 메시지만 "재시도"였고 실제로는 다시 보내지 않았습니다.
- 이제 타임아웃마다 Off를 다시 요청합니다(`nextRetry`). 요청 자체가 예외로 실패해도 매 프레임 반복하지 않고 타임아웃 간격을 지킵니다.
- Blocked 상태에서 새 점등을 거부하는 동작은 유지했습니다.

### 2-6. [사용자 결정] 두더지 위에 놓은 물건 허용 (`HuntNavigation.SegmentClear`)
- 기존 문제: 두더지가 물건의 0.3m 원 안에 있으면 모든 출발 선분이 막혀 "고립"으로 거부되었습니다.
- 변경: 굴의 departure 예외와 같은 방식으로, 선분 시작점이 물건 원 안이고 바깥 방향(`Dot(a - o, b - a) >= 0`)이면 그 물건 검사를 건너뜁니다.
- 원 밖에서 원 안으로 들어가는 선분은 여전히 막히므로, 원 안에 있을 수 있는 것은 출발점뿐이고 다시 들어갈 수 없습니다.
- 결과: 두더지 위에 놓은 물건도 등록되고 놀람이 발생합니다. 굴 보호, 개수 제한, 중복, 고립 거부 규칙은 유지됩니다.

### 2-7. [사용자 결정] 빛 버튼은 만회 대기 중에만 활성 (`HuntRound.cs`, `PrototypeHud.cs`)
- `LightEnabled`가 `Phase == AwaitingLight && LightsRemaining > 0`일 때만 true입니다.
- 땅속 이동, Emerging, Submerging 중에 누른 입력은 무시하고 소비하지 않습니다. PC의 F 키도 같습니다.
- 대기 중에는 명중 여부와 관계없이 1회 소비하는 규칙을 유지합니다. 마지막 빛이 빗나가면 실패합니다.
- 화면: 비활성일 때는 회색 "빛 · N회", 활성일 때는 노란 테두리가 깜빡이며 "빛 비추기! · N회"로 바뀝니다. 기본 버튼 스킨이 어두워서 배경색만 바꾸면 거의 보이지 않았기 때문에 테두리를 덧그렸습니다.
- 하단 안내 문구는 "빛은 두더지가 나왔을 때만"으로 바꿨습니다.

### 2-8. 문서
- `Audio/README.md`: 옛 설명("일반 바닥은 Earth")을 고쳤습니다.
- `README.md`: 빛 버튼 규칙과 두더지 위 물건 규칙을 반영했습니다.
- `Documentation/Integration-Report.md`: "검수 반영" 절을 추가했습니다.
- `Documentation/Final-PhoneTest.md`: "검수 반영 후 확인" 절을 추가했습니다.
  - 색 좌표는 미리보기 방향이 아니라 흰 상자 ↔ 흰 점으로 판단
  - 면적이 거의 늘지 않으면 의심할 점
  - 등록 기록 보는 법, 빛 버튼, 두더지 위 물건, 손전등 재시도, 깊이 허용치

## 3. 검사
- `unity recompile`: 오류 0, 경고 0
- 결과(Play 밖에서 실행): Floor 26 / Depth 20 / Behaviour 44 / Round 28 / Torch 21 / Impact 19 / Haptic 20 / Rules 18, 모두 통과
- 새로 추가한 검사
  - Depth: 등록 요청마다 디버그 사유와 중립 문구가 나뉘어 기록되는지
  - Round: Emerging 중 빛 비활성 / 소비 없음, 땅속에서 비활성 / 소비 없음, AwaitingLight에서 활성
  - Torch: Blocked 상태에서 Off를 다시 보내는지, 매 프레임이 아니라 타임아웃 간격인지
  - Behaviour: 두더지 위 물건이 등록 + 놀람 + 바깥으로만 이동하고 재진입하지 않는지, 1칸 복도에서 길을 끊는 물건은 "고립"으로 거부되는지
- 새 규칙에 맞춰 고친 기존 검사
  - 안전장치(IgnoreObstacles) 검사: 두더지를 가두는 방식을 "두더지 위치에 물건 주입"에서 "두더지 둘레 반지름 0.35m에 물건 8개 주입"으로 바꿨습니다. 출구 예외가 적용되지 않게 하기 위해서입니다.
  - Round 검사의 "땅속 빛도 소비"는 새 규칙에 맞게 바꿨습니다.
  - `TorchVerification.Live`는 AwaitingLight까지 진행한 뒤 빛을 누르게 바꿨습니다.
- Play 모드 실시간 검사(`TorchVerification.Live` 4개, `RoundVerification.PreviewLightWindow` → `VerifyLiveRescue` 3개)도 통과했습니다.
  - `VerifyLiveRescue`는 Preview와 **다른 eval 호출**로 실행해야 합니다. 카메라 자세가 다음 프레임에 반영되기 때문입니다.
- 2-2의 제외 규칙은 실제 AR 깊이가 있어야 작동하므로 PC 자동 검사로는 확인하지 못했습니다.

## 4. 남은 지적 사항 (사용자가 "폰 테스트 후"로 미룸, 수정하지 않음)
- 같은 물건 중복 등록 가능: 자동 등록 위치(윗면 중심)와 보정 위치(밑부분)가 0.3m 넘게 다를 수 있습니다(`PhoneDepthInput.cs`, `HuntSimulation.RegisterObstacle`).
- 스캔 중 새 칸이 생기면 1초마다 `PrepareScannedBoard`가 돌면서 HoleLayout 최대 120회 × 모든 굴 쌍 A*를 계산합니다(`PrototypeFlowHud.cs`). 프레임이 0.25초 넘게 멈추면 발 구르기 감지기가 초기화될 수 있습니다(`PhoneImpactInput.cs`). 성능은 추측이며 폰 확인이 필요합니다.
- 색 좌표: `ImageUv`의 행 우선 곱셈은 패키지의 `ARCoreBackground.shader`와 일치합니다. 다만 CPU 영상의 행 방향과 셰이더 텍스처 v 방향이 같은지는 미확정입니다. 바닥 스캔 진단 화면 미리보기(`Transformation.None` + Texture2D)는 위아래가 뒤집혀 보일 수 있습니다(추측).
- 사소한 문제
  - 감지기가 초기화되면 MicImpacts가 0으로 돌아가 소리 보조 검사가 잠깐 잘못 켜짐(`PhoneDepthInput.cs`)
  - 깊이 감지기 설정 일부는 시작할 때 한 번만 복사됨
  - 신뢰도 ± 버튼이 ScriptableObject를 직접 수정함
- 아직 결정 안 된 해석
  - 빛 판정 거리 2m를 3D로 잴지 수평으로 잴지
  - 플레이 중 덫 외 굴 숨김이 의도인지
  - 굴 배치와 등록 거부 조건이 "모든 굴 쌍 연결"로 계획서보다 엄격한 점
  - 일반 디버그 패널에 마이크/흔들림 신호가 없음
  - 폰에서 결과 화면 후 새 판을 하려면 항상 재스캔해야 함

## 5. 다음 순서 제안
1. 통합 APK 재빌드
2. `Final-PhoneTest.md` 순서대로 폰 통합 테스트(특히 "검수 반영 후 확인" 절)
3. 결과에 따라 색 좌표 → 물건 인식 정책/임시값 → 발 구르기 민감도 → LED/진동 → 여러 방 안정성 → 스캔 중 성능 순으로 조정

Claude Code