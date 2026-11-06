# 폴더 정리 — 2026-11-06

## 범위

- 게임 C#·에디터 도구 112개를 기능별 하위 폴더로 이동. Unity AssetDatabase.MoveAsset 사용, 기존 GUID 보존.
- Core 어셈블리 경계·네임스페이스·클래스 이름·게임 규칙 유지.
- 문서를 Design / Testing / Archive / Images로 분류하고 상대 링크 갱신.
- 긴 이전 README는 Archive에 보존하고 현재 안내 작성.
- Track A/B 도구는 AgentScripts/Archive/Legacy, 일회성 수치 변경 도구는 Archive/Migrations로 분리.
- 루트 효과음 MP3 11개를 ModelSources/Audio/OriginalEffects로 이동하고 변환 도구의 입력 경로 갱신.
- Assets/Logs의 캡처와 메타 파일을 Logs/Reviews/ImportedFromAssets에 보존. 빈 Assets/Builds·Assets/Logs는 Unity에서 제거.
- 모델·음원 원본, 라이선스, 이전 빌드, Unity 캐시는 삭제하지 않음.

Resources·플러그인·XR 설정·씬·모델·설정 에셋 경로는 그대로 유지한다. `.gitignore`에 Assets 내부의 빌드·로그 출력 방지 규칙을 추가했다. Git 제외는 Unity import를 막지 않으므로 도구의 출력은 루트 Builds/Logs를 사용한다.

## 확인

검증 결과는 정리 완료 시 아래에 기록한다. 폴더 이동과 코드 재설계는 구분하며, 대형 클래스 분할·Boss 접두사 변경·데이터 구조 변경은 이번 범위에 포함하지 않는다.

- Unity 컴파일 통과.
- 유지한 기존 에셋/폴더 GUID 621개 동일, 이동한 C# 112개 포함.
- 로컬 Markdown 링크 누락 0개.
- 기존 규칙 검증 65개와 실제 Play 포획·전투 연결 검증 14개, 총 79개 통과.
- 원본 음원 11개와 문서 이미지 13개의 바이트 동일성 확인.
- CLI 상태 조회 중 도구의 `editor status` 명령 해석 오류가 기록되었으나, 컴파일 및 게임 검증은 통과.
- 루트 효과음 폴더는 비어 있으나 삭제 명령이 자동 승인 정책에 차단되어 남아 있음.
- 실기기 테스트·APK 빌드·커밋·푸시는 이번 작업에서 수행하지 않음.

## 후속 미사용 파일 정리

사용자의 삭제 요청으로 AgentScripts/Archive의 옛 도구와 완료된 마이그레이션은 휴지통으로 이동했다. 위 Archive 설명은 폴더 정리 직후의 기록이다. 자세한 삭제·보존 기준은 [미사용 파일 정리](Unused-Cleanup.md)를 참고한다.
