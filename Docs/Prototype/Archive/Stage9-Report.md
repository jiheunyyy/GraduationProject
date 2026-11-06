# 9단계 — 오프닝과 플레이 진입

## 구현

- 첫 실행에 안내 한 장: 이어폰, 소리=방향/진동=거리, 여러 방 바닥 연결 스캔, 물건/문턱 주의, 놓은 물건 유지.
- 화면 터치/클릭 또는 PC Enter로 안내를 닫습니다. 같은 입력으로 게임까지 시작되지 않습니다.
- 기존 단일 설정 `Settings/PrototypeSettings.asset`의 Skip Opening을 켜면 바로 준비 화면으로 갑니다. 배포 기본값은 꺼짐입니다.
- 폰은 안내가 끝나면 선택된 입력 센서를 시작합니다. 발 구르기 모드에서는 마이크 권한을 요청하고 스캔 중 주변 소음을 측정합니다. 뒷면 톡톡 모드는 마이크를 열지 않습니다. PC는 마이크를 자동 시작하지 않습니다.
- 폰 스캔 화면은 실제 관측 면적/굴 수, 바닥 기준 배치, 마이크 재시도/톡톡 전환, 시작 버튼을 제공합니다. 새 관측 칸이 늘어나면 최대 1초 간격으로 굴 배치 조건을 확인합니다. 시작할 때 최신 스캔으로 다시 검사합니다.
- 게임과 결과 화면은 PC와 같은 `HuntRound`/`PrototypeHud`를 사용합니다. 결과에는 성공/실패, 시간, 발 구르기, 물건, 빛 사용 수를 표시합니다. 폰의 다시 하기는 바닥 재스캔으로 돌아갑니다.
- 시험 화면은 오른쪽 위 버튼 또는 PC F8로 엽니다. 진입 시 게임을 일시 정지하고 빛·소리·진동을 정지합니다. 복귀 시 이전 정지 상태를 복원합니다. 시험 화면 안에서는 기존 게임 진행 시험 버튼을 사용할 수 있습니다.
- PC에서 시험 화면을 열면 마우스 잠금을 풀어 버튼을 누를 수 있습니다.

## 변경 파일

- `Scripts/Output/PrototypeFlowHud.cs`: 안내, 폰 스캔 화면, 면적별 자동 배치 검사, 시험 화면 진입/복귀.
- `Scripts/PrototypeBootstrap.cs`: 오프닝 상태, 시작 차단, 센서 시작, 화면 전환, 일시 정지.
- `Scripts/Output/PrototypeHud.cs`: 폰에서도 게임/결과 사용, 실제 현재 재질 표시, 폰용 재스캔/빛 입력.
- `Scripts/Output/PrototypeAudioOutput.cs`: 시험 화면 정지 시 효과음 처리 횟수를 보존해 복귀 때 과거 소리를 반복하지 않음.
- `Scripts/Input/ArFloorScanner.cs`: 안내 중 스캔 표본 수집 방지.
- `Scripts/Input/DesktopInputAdapter.cs`: 시험 화면 진입 시 마우스 잠금 해제.
- `Editor/OpeningVerification.cs`: 오프닝/건너뛰기/정지·복귀 검사.
- `Editor/PrototypeAndroidBuild.cs`: Stage9 APK 출력.
- `Documentation/Stage9-OpeningPreview.png`, `Stage9-ScanPreview.png`: PC에서 확인한 화면. 실제 AR 카메라 영상이 아닌 UI 미리보기입니다.
- `Documentation/Stage9-Report.md`, `Final-PhoneTest.md`, 루트 README: 변경 내용과 통합 시험 순서.

## 확인

새 실제 Play 검사 14개와 Skip Opening 실행 검사 1개, 기존 라운드 검사 25개로 합계 40개 통과. 안내 중 시작 차단, 마이크 미요청, 안내 닫기, 카운트다운, 시험 화면에서 시간/입력 정지, 복귀 재개, 기존 정지 상태 보존, 소비된 빛 효과음 재생 방지, 재시작을 확인했습니다. 첫 실행/건너뛰기 각각 Play로 실행했습니다. 실제 프레임 진행 226회 이상 및 UI 미리보기 7,878프레임까지 확인했습니다. 최신 컴파일/Play 콘솔 오류 0.

기존 TrackA/TrackB/Shared 변경 없음. 커밋은 하지 않았습니다. 폰 실측은 사용자 계획대로 마지막 통합 시험에 남겼습니다.

## 미확정 항목

8단계 픽셀 대응 실측과 실제 색 지도 게임 적용은 남아 있습니다. 마이크 민감도/기본 입력 방식, 실제 LED 또는 화면 효과 선택, 장애물 자동 인식 또는 터치 보정 위주 선택, 진동 수치, 방 왕복 후 추적 안정성도 폰 결과에 따라 확정해야 합니다. 이번 단계에서 이 선택을 대신 확정하지 않았습니다.

## 최종 APK

- `Builds/Android/Prototype_Stage9.apk`
- 최종 빌드 성공, 오류 0. 실제 APK 52,579,726 bytes (약 50.1 MiB).
- SHA-256: `7AA71C5D148CA3EAA94123B67512B0FA5496344E51AEFDDFE4024D4616B5618D`
- APK v2 서명 검증 통과. Android 최소 API 34 / 대상 API 36 / ARM64 / 마이크·진동 권한 확인.
- 안내 표시 기본값 `skipOpening=false` 유지. Play 종료, Editor 대상 StandaloneWindows64 복원.
- 다음은 Final-PhoneTest.md 순서의 통합 폰 테스트입니다. 결과 정리·단순 조정은 솔 · 미디엄, 좌표/추적/인식 코어 문제 분석은 아스트라 · 미디엄을 추천합니다.
