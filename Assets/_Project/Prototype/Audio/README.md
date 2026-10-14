# 준비할 소리

파일 위치: `Assets/_Project/Prototype/Audio/`.
파일 교체는 `Settings/PrototypeSettings.asset`의 Materials 목록에서 Movement Loop에 연결합니다.
8단계는 재질 6종을 사용합니다. 빈 항목은 재질별 임시 모노 소리로 재생됩니다. 실제 색 지도 검증 전 일반 게임 바닥은 Earth이며, 가상 6구역 시험에서 모든 전환을 확인할 수 있습니다. 놀람 정지·굴 도착·결과 화면 때 이동 소리는 멈춥니다.
UI 효과음은 설정의 Scare Clip / Success Clip / Failure Clip / Flash Clip에 연결합니다. 빈 항목은 임시 2D 소리로 재생합니다.
재질 변경 시 Audio Crossfade Seconds(기본 0.3초) 동안 기존 소리와 새 소리를 섞습니다. 진동은 재생 중인 짧은 패턴이 끝난 뒤 새 재질을 적용합니다.

| 권장 파일명 | 용도 | 채널 | 길이 시작안 | 루프 |
|---|---|---|---|---|
| move_water.wav | 물 이동 | 모노 | 2~5초 | 이음새 없이 |
| move_brick.wav | 벽돌 이동 | 모노 | 2~5초 | 이음새 없이 |
| move_grass.wav | 풀 이동 | 모노 | 2~5초 | 이음새 없이 |
| move_earth.wav | 흙 이동 | 모노 | 2~5초 | 이음새 없이 |
| move_sand.wav | 모래 이동 | 모노 | 2~5초 | 이음새 없이 |
| move_stone.wav | 돌 이동 | 모노 | 2~5초 | 이음새 없이 |
| ui_startle.wav | 화면 ! 효과 | 모노 또는 스테레오 | 0.1~0.5초 | 안 함 |
| ui_success.wav | 성공 | 모노 또는 스테레오 | 0.5~2초 | 안 함 |
| ui_failure.wav | 실패 | 모노 또는 스테레오 | 0.5~2초 | 안 함 |
| ui_flash.wav | 빛 버튼 연출 | 모노 또는 스테레오 | 0.1~0.5초 | 안 함 |

WAV PCM, 44.1kHz 또는 48kHz, 16/24bit를 권장합니다. 이동음은 좌우 방향 효과나 큰 잔향을 미리 넣지 않습니다.
여섯 이동음의 체감 음량을 비슷하게 맞추고, 긴 앞뒤 무음과 클릭음을 피합니다.
이동음은 Unity에서 3D 공간화하고 UI음은 2D로 재생합니다. 숨 상태를 소리 파일로 표현하지 않습니다.
