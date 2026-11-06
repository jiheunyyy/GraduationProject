# 통합 프로토타입

실행 씬: `Scenes/Prototype_Main.unity`

일반몹은 몰이 → 포획 → 반격 없는 전투 → 몰이 결과로 진행합니다. 시작 화면의 보스전은 별도 전투 프로필과 반격·카메라 방향 회피를 사용합니다. 콤보·마법·조준·부위 판정은 공통입니다.

## 코드 위치

| 폴더 | 역할 |
|---|---|
| `Scripts/App` | 초기화, 전체 게임 흐름, 중앙 설정, 필드 준비 |
| `Scripts/Core/Hunt` | 몰이·굴·오브젝트·센서 규칙 |
| `Scripts/Core/Combat` | 턴·콤보·마법 공격 규칙 |
| `Scripts/Core/Field` | 바닥·색상·바이옴·스캔 규칙 |
| `Scripts/Core/Inventory`, `Quests`, `Records`, `Input` | 아이템·퀘스트·기록·입력 규칙 |
| `Scripts/Combat` | 몬스터·마법 데이터와 공통 전투 컨트롤러 |
| `Scripts/Input` | AR·카메라·손동작·음성·기기 입력 |
| `Scripts/Output/UI`, `World`, `Rendering` | 화면 UI·월드 표현·렌더링 |
| `Scripts/Output/Audio`, `Haptics`, `Diagnostics`, `Records` | 음향·진동·진단·저장 |
| `Editor/Build`, `Inspectors`, `Setup`, `Verification` | 빌드·Inspector·씬 구성·규칙 검증 |

`Scripts/Core/MoleHunt.Prototype.Core.asmdef`는 그대로 유지했습니다. Core 파일은 이 폴더 아래에서 관리하며, Unity 런타임 연결 코드를 옮겨 넣지 않습니다. 클래스·네임스페이스는 폴더 정리로 변경하지 않았습니다. `BossBattle` 계열 이름의 코드도 일반몹과 보스가 공유합니다.

## 데이터와 에셋

`Settings/PrototypeSettings.asset`은 전체 연결의 시작점입니다. 몬스터·마법·아이템·퀘스트·손 인식·오브젝트·바이옴은 각각 연결된 에셋에서 편집합니다. 모델·음향·Resources·ARRig·씬의 기존 위치는 유지합니다.

- [문서 목록](../../../Docs/Prototype/README.md)
- [공통 전투](../../../Docs/Prototype/Design/Shared-Monster-Combat.md)
- [데이터 편집](../../../Docs/Prototype/Design/Gameplay-Data-Assets.md)
- [개발·검증 도구](../../../AgentScripts/README.md)
- [이전 README와 단계별 이력](../../../Docs/Prototype/Archive/Prototype-README-before-organization.md)

과거 문서의 빌드·검증 수치는 당시 상태입니다. 최신 소스의 모바일 실기기 검증 완료를 뜻하지 않습니다.

## 실행 책임 분리

- `GamePauseState`: 수동·설정·진단·전투·재질/진동 시험의 정지 사유. 해제는 해당 사유만 제거한다. 설치·철거·인벤토리는 현재 도구 상태를 읽어 시간 정지 여부를 판단하되 설치 요청 처리는 허용한다.
- `PreparationFlow`: 스캔 확정, 보여 준 필드, 준비 단계 뒤로 이동, 음성 재확인. UI를 숨겨도 진행 상태를 보관한다.
- `RoundSettlement`: 퀘스트 정산·기록·경험치 이벤트·저장 재시도. Bootstrap은 전투 분기보다 먼저 재시도를 호출한다.
- `FieldObjectRuntime`: 오브젝트 사용 횟수·쿨다운·장애물 가림·미전달 터치 환불.
- `BossBattleController`: 일반몹과 보스의 공통 전투 진행 연결.
- `BattleHud` / `BattleDesktopInput` / `SpellEffects`: 전투 화면·PC 입력·마법 광선과 소리.
- `BattleEnvironmentScope`: 전투 중 몰이 환경 정지 및 기존 스캐너·보드·카메라 상태 복구.

기존 `PhoneVoiceInput.FreezeGame`은 개발 도구 호환용이며, setter는 Manual 사유만 변경한다. 새 기능은 자기 PauseReason을 사용해야 한다. 게임 규칙/에셋·클래스 이름·네임스페이스는 유지했다. Bootstrap에는 필드 구성과 앱 흐름 연결이 여전히 남아 있으며 전체 의존성 제거를 완료한 구조는 아니다.
