# 공격 기술 에셋 편집

기술 이름·조합·피해량은 ScriptableObject 에셋에서 관리한다. 전투 코드에는 기본 기술 목록이나 하드코딩된 대체 목록이 없다. 현재 21개 기술은 기존 값 그대로 이전했다.

## 기존 기술 수정

Unity Project 창에서 `Assets/_Project/Games/MoleHunt/Settings/Spells`를 연다. 예를 들어 `ATK-013_펀치.asset`을 선택하면 Inspector에서 다음 값을 수정할 수 있다.

| 필드 | 의미 |
|---|---|
| Id | 고유 식별자. 이름을 바꿔도 유지 |
| Display Name | 화면에 표시할 기술명 |
| Sequence | 입력 순서 배열. Rock=주먹, Scissors=가위, Paper=보 |
| Damage | 기술 자체의 기본 피해량. 명중 부위 배율은 몬스터 에셋의 Parts에서 별도 적용 |

현재 1·2·3동작 기술은 각각 3·6·12개다. 4·5동작 기술은 미등록 상태다. 입력 길이에 따른 자동 피해 증가나 짧은 조합으로의 대체 발동은 없다.

## 새 기술 추가

1. Project 창에서 우클릭 → Create → Mole Hunt → Combat → Attack Spell을 선택한다.
2. 고유 Id, Display Name, Sequence, Damage를 입력한다. 기술을 복제해서 시작해도 되지만 Id와 조합은 바꿔야 한다.
3. `Assets/_Project/Games/MoleHunt/Settings/Spells/AttackSpellDatabase.asset`을 선택한다.
4. Spells 목록에 새 기술 에셋을 추가한다. 에셋을 만들기만 하고 목록에 넣지 않으면 전투에서 사용되지 않는다.
5. 보스전을 새로 시작하거나 다시 도전한다. 현재 진행 중인 전투는 시작 당시 데이터 복사본을 사용한다.

4·5동작 기술도 같은 방법으로 Sequence의 길이를 늘려 등록한다. 조합 전체와 길이가 정확히 일치해야 해당 기술이 선택된다. 6동작 이상을 등록하려면 `PrototypeSettings.asset`의 Player Battle → Maximum Combo도 함께 늘린다.

## 오류 확인

기술과 데이터베이스 Inspector에 오류를 표시한다. 빈 ID·기술명·조합, None 동작, 같은 동작의 연속, 0 이하 피해량, 목록의 빈 에셋, 중복 ID·조합은 허용하지 않는다. 잘못된 데이터로는 새 전투를 생성하지 않으며 Console에도 원인이 표시된다.

게임이 읽는 목록은 `PrototypeSettings.asset`의 Attack Spells 필드로 지정한다. 현재 기본 데이터베이스를 연결해 두었다. 다른 테스트용 목록을 만들면 이 참조만 교체할 수 있다.

## 코드와 데이터의 역할

- `AttackSpellDefinition`: 기술 하나의 편집 데이터.
- `AttackSpellDatabase`: 사용할 기술 에셋 목록과 유효성 검사.
- `AttackSpellCatalog`: 전투 시작 시 만든 데이터 복사본과 전체 조합 검색. 기술명·피해량 목록을 코드에 선언하지 않는다.
- `BossBattle`: 전달받은 목록을 이용한 콤보·명중·체력·턴 처리.

기술별 Presentation에서 광선 색·굵기·시간·출발 위치·시전음·음량을 조절한다. 명중 판정은 공통 즉시 공격이며, 범위·지속 피해·속성 등 새로운 효과 알고리즘은 아직 구현되지 않았다. [전체 게임 데이터 편집 안내](Gameplay-Data-Assets.md)를 참고한다.

## 검증

2026-11-06: 이전 전후 21개 기술의 ID·이름·조합·피해량 일치 확인. Unity 컴파일, 전투 규칙 55개, 에셋 데이터 18개, 플레이 연결 18개 검증 통과. 에셋 값 수정의 반영, 진행 중 전투 데이터 보존, 새 4동작 기술의 독립 등록, 잘못된 데이터 차단을 확인했다. 실기기 테스트는 수행하지 않았다.
