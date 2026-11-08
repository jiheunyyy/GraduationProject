# 몬스터 데이터베이스 — Signal Hunter

## 제품과 데이터 경계

- 기존 두더지 몰이 브랜치: `feature/prototype-voice-cozy-ui` (`92e6051` 보존).
- 새 게임 브랜치: `codex/signal-hunter`.
- 공통 AR·몰이·전투·손 인식 코드는 재사용한다. 게임 이름, 화면, 저장 경로, Android 패키지, 밸런스 에셋은 분리한다.
- 새 게임 전용 데이터의 진입점은 `Assets/_Project/Games/SignalHunter/Settings/Content/Catalog.asset`이다.
- 계획의 여러 데이터베이스 참조는 `SignalHunterCatalog` 하나에 모았다. 기존 `PrototypeSettings`가 새 게임의 도감·성장 정책에 의존하지 않도록 하는 제품 경계다. 몬스터·프로필·마법·재료·아이템·레시피는 개별 에셋으로 편집한다.
- `SignalHunterApp.Awake`와 검증에서 같은 `catalog.Validate(settings)`를 호출한다.

## 선택 및 스냅샷

`MonsterSelection.Select`는 Walkable 셀의 최다 재질을 구한다. 동률이면 열거 순서가 빠른 재질을 쓴다. 모든 등록 몬스터가 후보이며 선호 재질의 가중치는 `preferredFloorBonus`(3)를 곱한다. 빈 필드/가중치 합 0이면 기본 몬스터를 쓴다. 같은 후보 순서와 시드는 같은 결과를 낸다. 결과에는 ID·최다 재질·점유율·추첨 이유가 있다.

`FieldLifecycle.Replace`의 규칙 생성 전에 새 런타임 복사본을 만들고 모델·초상화·규칙을 재연결한다. 같은 ID여도 새 복사본을 적용한다. 선택/검증이 실패하면 현재 복사본을 유지하고 세션당 경고를 한 번 기록한다. 실제 몰이 시작 이후 대상은 고정되며 포획 전투는 그 개체를 다시 복사한다.

| 임시 몬스터 | 선호 바닥 | 속성 | 예정 재료 |
|---|---|---|---|
| 두더지 | 흙, 나무 | 대지 | 털 1~2 |
| 풀두더지 | 풀 | 바람 | 털 1 |
| 서리두더지 | 물, 돌, 모래 | 얼음 | 발톱 1 |

새 디자인이 아닌 Prefab Variant 색상 변형이다. 몰이 프로필은 공유하고 색상 변형의 전투 프로필은 모델 참조를 맞추기 위해 복사한다. 부위 경로/전투 규칙은 원본과 같다.

보스는 1단계(경험치 150), 2단계(HP 650, 경험치 250)를 둔다. `BattleCompletion`에 단계 번호와 스냅샷 보상이 포함된다. 클리어한 다음 단계까지 입장 가능하다. 단계 보스 재도전은 해당 개체와 보상을 유지하고 새 전투 ID 및 도전 횟수를 사용한다. 기존 단계 없는 테스트 보스는 원래 testBoss 경로를 유지한다.

## 마법·재료 스키마

- `SpellAcquisition.Level`: 지정 레벨에서 자동 해금.
- `RecipeCraft`: `craftedSpellIds`에 있을 때만 사용 가능. 레벨/레시피 소지만으로 해금되지 않는다.
- 기존 21종은 Level. 1동작 Lv.1·16 피해, 2동작 Lv.2·24 피해, 3동작 Lv.3/4/5·32/40/48 피해(임시 밸런스). 같은 마법의 레벨 비례 위력 증가는 없다.
- 전투는 전체 데이터 검증 후 사용 가능 항목을 복사한다. 잠긴 데이터의 오류도 감추지 않는다.
- 제작형 검증 에셋은 `Settings/Combat/Spells/Test/CraftSpell.asset`에만 있으며 실제 마법 목록에는 없다.
- `ElementDefinition`과 카탈로그 상성 표는 데이터만 있다. 전투 피해에는 적용하지 않는다.
- `MaterialAsset`, `ItemDefinition`(Consumable/Equipment), `RecipeDefinition`을 개별 SO로 관리한다. 소모품은 기존 HuntItemAsset을 참조한다.
- 레시피 결과는 마법 또는 아이템 하나다. 제작형 마법마다 등록된 레시피가 하나 있어야 한다. 재료/레시피 드랍은 확률·수량·중복·등록 참조를 검증한다.
- 실제 드랍 지급 시점은 토벌 승리로 예정한다. 현재 지급·재료 소비·제작·장착·장비 효과는 없다.

## 진행도 v2

`persistentDataPath/SignalHunter/progress.json`에 경험치, 지급 ID, 도감, 레시피/제작 마법 ID, 보스 클리어 단계, 두 종류 충전 횟수를 저장한다. v1의 경험치와 지급 ID는 유지한다. 이벤트 종류별 접두사를 붙인 하나의 `grantedSources` 목록으로 중복을 방지한다.

- 발견: `seen:<roundId>` — 실제 몰이 시작.
- 포획: `captured:<roundId>` — 몰이 성공.
- 토벌: `defeated:<encounterId>` — 포획 전투 승리.
- 경험치: `round:<roundId>`, `battle:<encounterId>`.
- 보스 해금: `bossStage:<encounterId>`.
- 소모: `spend:<roundId>`, `bossSpend:<encounterId>`.

읽기 실패 시 원본 파일을 덮지 않는다. 발생 순서와 시각을 보존한 pending 이벤트를 모으고 2초 간격으로 재시도한다. 복구 후 디스크에 pending을 합치고 실제 Player 객체를 교체하여 레벨·해금·UI도 동기화한다. 재지급은 원래 레벨업 결과를 덮지 않으며, 복구 중 이미 지급된 ID는 결과를 중복 상태로 갱신한다.

저장은 임시 파일→원자적 교체, 이전 유효 파일은 `.bak`에 보관한다. 손상 파일은 `.corrupt-*`로 보존한다. 미래 버전은 읽기 잠금 상태로 두고 덮지 않는다. 모바일 강제 종료 시 메모리에만 남은 pending 이벤트까지 보장하는 저널은 이번 범위에 없다.

## 검증

`VerifySignalProgress.Core/Runtime`은 임시 폴더를 사용한다. Runtime은 실제 몰이 시작·포획 전투·보스 완료·재도전·앱 복구 틱을 거친다. `VerificationScope`는 일반 회귀 검증 중 Signal Hunter 보상/횟수/선택/필터를 억제하고 원복한다. 제품 연결 검증만 임시 ProgressStore를 연결하고 억제를 해제한다.

실기기 AR 추적·손 마스크·성능과 Android 저장 복구는 Fold4/S25 Ultra에서 별도 확인해야 한다.
