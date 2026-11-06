# 7단계 구현 보고

재질 6종 패턴 버튼과 거리 슬라이더, 가까이/중간/범위 밖 버튼, 반복 시험, 소리 동시 시험, 즉시 중지를 구현했다. 이전 입력·손전등·깊이 시험으로 이동할 수 있다. 사용자 결정에 따라 실제 폰 시험과 패턴 조정은 전체 기능 구현 후 한 번에 한다.

## 출력 처리

- 재질이 패턴 시간/기본 세기를 정하고, 거리 배율을 각 구간에 곱한다. 기본 배율은 0.2m 이내 0.85, 3m 이상 0, 중간은 선형 감소다.
- 게임에서 두더지가 이동할 때 짧은 패턴을 연이어 재생한다. 시작 시점의 재질·수평 거리·세기를 한 주기 동안 유지한다. 놀람 정지, 추적 손실, 게임 정지, 판 종료, 새 판, 앱 비활성 때 취소한다.
- `VibratorManager.getDefaultVibrator()`와 `hasVibrator()`/`hasAmplitudeControl()`를 사용한다. `VibrationEffect.createWaveform(long[], int[], -1)`로 한 번만 요청하고 다음 주기는 Unity가 예약한다. 0세기는 요청하지 않는다. 진폭 미지원이면 0이 아닌 구간만 DEFAULT_AMPLITUDE로 바꾸며, 세기 조절이 됐다고 표시하지 않는다.
- 기존 공용 빌드 후처리가 VIBRATE 권한을 추가한다. 이번 변경은 Prototype 폴더 안에만 있다.
- 설정 패턴을 복사해 시작 시점 자료로 만든다. 잘못된 배열 길이, 음수 시간, 범위 밖 세기, 0 또는 10초 초과 주기는 거부한다. 설정은 기존 하나의 `PrototypeSettings.asset`을 사용한다.
- 진동 시험 소리는 재질별 임시 2D 소리이며 설정의 이동 클립으로 교체할 수 있다. 진동 계산은 오디오로부터 독립적이다. 실제 게임의 기존 3D 이동 소리 출력은 그대로 사용한다.

공식 API 근거: [Android VibrationEffect](https://developer.android.com/reference/android/os/VibrationEffect), [진폭 지원 조회](https://developer.android.com/reference/android/os/Vibrator#hasAmplitudeControl()).

## 검증

| 검사 | 통과 |
|---|---:|
| 거리 세기·waveform·미지원 대체·설정 오류·재질 6종 | 20 |
| Play에서 소리 동시 요청·시작 시점 자료 유지·수평 거리·중지/추적/정지/비활성 | 8 |
| 프레임 진행과 진동 화면 미리보기 | 1 |
| 깊이 후보/등록 회귀 | 19 |
| 기존 경로·행동 | 42 |
| 판 흐름 | 25 |
| 충격 입력 | 19 |
| 손전등 상태기계 | 19 |

합계 153개 통과, 컴파일 성공, 편집기 콘솔 오류 0개. 실행 검사에서는 비동기 대기 사이 프레임이 1278 증가했다. `Stage7-HapticPreview.png`는 PC 미리보기다. 실제 기기 진동, 진폭 차이, 짧은 패턴 구별, 소리·진동의 지연은 미검증이며 [폰 체크리스트](Stage7-PhoneTest.md)로 최종 통합 시험 때 확인한다.

모델 추천: 솔 미디엄으로 구현, 패턴 숫자/화면 수정은 솔 라이트, 복잡한 기기별 API 오류 조사에는 아스트라 미디엄.

## Android 산출물

- `Builds/Android/Prototype_Stage7.apk`, 최종 빌드 성공 / 오류 0개.
- 실제 파일 크기 52,540,874바이트(약 50.1MiB), APK v2 서명 검증 통과.
- 최소 API 34, 목표 API 36, ARM64, ARCore Depth 필요. 최종 APK의 VIBRATE 권한을 확인했다.
- SHA-256: `CF87FFC17D7A28A423C0008BD4D125D8DA77D536B135166AD29A03B8A2D39BCE`.
- 추가 실행 확인: 진동 시험 버튼은 게임 진행을 정지하고 기존 이동 AudioSource를 중지한 뒤 진동 시험을 시작했다.
