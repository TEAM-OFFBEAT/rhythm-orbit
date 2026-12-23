public enum Judgment { PERFECT, GOOD, MISS, SKIPPED }
public enum GameState { ATTACK, DEFENSE, TURN_CHANGE, END }
public enum NoteType { HIGH, LOW }
public enum GameResultType { P1Win, P2Win, CommunicationSuccess }
public enum PacketType
{
    PING, PONG,        // 클럭 동기화 — RTT 측정으로 두 기기의 dspTime 오프셋 계산
    GAME_START,        // 클럭 동기화 완료 후 양측 게임 시작 (P1/P2 역할 + firstAttackerId 포함)
    GAME_END,          // 게임 세션 종료
    NOTE_CREATED,      // 공격 노트 실시간 스트리밍 (탭 발생 즉시 전송)
    JUDGMENT,          // 방어 판정 결과 — 공격자 미러뷰 시각 동기화 전용 (정신력 처리 없음)
    SANITY_CHANGE,     // 정신력 변화량 — 공격 패널티 + 방어 미스 수치 동기화
    REPLAY_REQUEST,    // 다시하기 요청
    RETURN_TO_LOBBY,   // 양측 다시하기 동의 후 로비 모드 선택 창으로 복귀
    SCENE_READY,       // 양측 MainLoop 씬 로드 완료 확인
    GAME_CLOCK_SET,   // Host → Guest: 양측 SCENE_READY 후 Host가 계산한 fresh 게임 시작 DSP 시간
    ATTACK_COMPLETED, // 공격 종료 시 최종 전달 수 확인
    GHOST_NOTE_SELECTED // 공격자가 확정한 유령 노트와 변환 시점
}
public enum TimeSignatureMode { FourFour, ThreeFour }
