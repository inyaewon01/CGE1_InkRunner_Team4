# 스프라이트 아틀라스

새 아트와 수정한 아트는 용도가 같은 기존 아틀라스에 반영하고, 씬이나 프리팹에서 해당 스프라이트를 사용하는 것까지 확인한다. 기존 페이지의 빈 공간과 재배치 가능성을 먼저 확인하고, 들어가지 않을 때 같은 카테고리의 다음 페이지를 추가한다.

| 카테고리 | 프로젝트 위치 | 포함하는 그림 |
| --- | --- | --- |
| 배경 오브젝트 | `Assets/Sprites/BackgroundProps/Background_Props.png` | 배경 소품, 구름, 전경 바위와 소나무. 렌더링 순서는 씬에서 지정한다. |
| 지형 | `Assets/Sprites/BlackInkPrototype/Environment/Terrain_Atlas.png` | 발판, 시작 지형, 다리 본체와 앞 난간 |
| 캐릭터 | `Assets/Sprites/InkRunnerCharacter/` | 흑·백 폼의 동작별 프레임 |
| 잉크 효과 | `Assets/Sprites/InkLine/` | 잉크 획과 효과 |

기존 페이지를 갱신할 때는 사용 중인 슬라이스 이름, 피벗, Unity 참조를 보존한다. 배경 프롭과 지형은 연결된 `Art` 폴더의 PNG 사본도 같은 내용으로 맞춘다.
