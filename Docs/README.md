# 문서

지금의 구조를 설명하는 문서와 과거의 개발 기록을 구분합니다.

## 먼저 볼 것

- [설계 개요](Architecture.md): 계층, 핵심 클래스, 게임과 엔진의 경계, 저장과 검증 방식

## 기능별 설계와 데이터 편집

- [시그널 헌터 메인 화면](Design/Main-Screen.md), [몬스터 선택·도감·성장·획득 경로](Design/Monster-Database.md)
- [일반몹·보스 공통 전투](Design/Shared-Monster-Combat.md)
- [몬스터 데이터](Design/Monster-Assets.md), [몰이 대상 데이터](Design/Hunt-Target-Assets.md)
- [공격 마법 기획](Design/Attack-Magic-Design.md), [마법 에셋 편집](Design/Attack-Spell-Assets.md)
- [게임 데이터 편집](Design/Gameplay-Data-Assets.md)
- [오브젝트 연출 설정](Design/Object-Presentation-Assets.md)
- [손동작 인식](Design/HandGestureIntegration.md)
- [UI 디자인](Design/UI-Design-Guide.md)

## 시험

- [보스전·전투 검증](Testing/Boss-Battle-Test.md)
- [기존 폰 통합 시험 안내](Testing/Final-PhoneTest.md): 이전 단계 기준이며 최신 전투·손 가림 검증은 별도 필요.
- 자동 검증 스크립트의 실행 방법은 [개발용 도구](../Tools/README.md)에 있습니다.

## 개발 기록 (`Archive/`)

단계별 구현, 폰 시험, 날짜별 수정 기록입니다. 쓰인 당시의 상태를 적은 것이라 지금의 사양으로 읽으면 안 됩니다.

- [코드 정리 기록 (2026-11-27)](Archive/2026-11-27-code-cleanup.md): 폴더·이름·서식·클래스 구조를 정리한 과정. **옛 이름과 새 이름의 대응표**가 여기 있습니다. 이보다 앞선 기록과 커밋에는 옛 이름(`Prototype`, `MoleHunt.Prototype`, `PrototypeBootstrap`, `AgentScripts` 등)이 그대로 나옵니다.
- [시그널 헌터 README의 2026-11-26 판](Archive/2026-11-26-signal-hunter-readme.md): 기능을 붙여 가던 때의 구현·검증 기록
- [폴더 정리 기록 (2026-11-06)](Archive/2026-11-06-folder-organization.md), [미사용 파일 정리 (2026-11-06)](Archive/2026-11-06-unused-cleanup.md)
- 그 밖에 `Stage1`~`Stage9` 보고서와 폰 시험 기록, 날짜별 수정 기록이 있습니다.

## 이미지 (`Images/`)

문서에 쓰는 단계별 화면 캡처입니다. `Images/SignalHunterUi/`는 시그널 헌터의 메뉴·보스전 화면입니다(2026-11-24, 에디터 세로 미리보기).

[리뷰 캡처](Images/Reviews)에는 화면 확인에 쓴 PNG를, [아트 비교](Images/Reviews/Art)에는 모델·조명·배치의 전후 사진을 모읍니다. 자동 검증 중에만 쓰는 임시 이미지는 `Temp`에 둡니다.

새 기능의 현재 설명은 `Design/`에, 실행할 수 있는 시험 안내는 `Testing/`에, 끝난 작업의 이력은 `Archive/`에 둡니다.
