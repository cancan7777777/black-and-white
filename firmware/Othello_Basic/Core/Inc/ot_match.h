#ifndef OT_MATCH_H
#define OT_MATCH_H
#include "othello.h"

#define OT_WIN_SCORE 188u
#define OT_CHALLENGE_STAGES 4u
#define OT_DEFAULT_SECONDS 180u
#define OT_MAX_SECONDS 3600u
#define OT_COMPUTER_DELAY_MS 250u
#define OT_UNDO_CAPACITY 64u

/* Mode value 3 was used by the previous standalone board opponent. */
typedef enum { OT_CASUAL, OT_CHALLENGE, OT_TIMED, OT_EXTERNAL_AI = 4 } OtMode;
typedef enum { OT_RUNNING, OT_PAUSED, OT_EDITING, OT_FINISHED } OtPhase;
typedef enum { OT_RESULT_NONE, OT_RESULT_BOARD, OT_RESULT_TIME, OT_RESULT_EXIT,
               OT_RESULT_WIN, OT_RESULT_OVER } OtResult;
typedef enum { OT_START, OT_PAUSE, OT_RESUME, OT_END, OT_RESTART,
               OT_SET_MODE, OT_TOGGLE_EDIT, OT_UNDO, OT_SIDE } OtControl;
typedef enum { OT_ACTION_NONE, OT_ACTION_EDIT, OT_ACTION_UNDO } OtBoardAction;

typedef struct {
    OtGame game;
    uint8_t was_edit;
} OtUndoPosition;

typedef struct {
    OtGame game;
    OtMode mode;
    OtPhase phase, before_edit;
    OtResult result;
    uint32_t round, total, remaining_ms[2], elapsed_ms, clock_ms;
    uint16_t limit_seconds, computer_wait_ms;
    uint8_t losses, edited, clock_seen, stage, total_half_point, standby, player_side;
    OtUndoPosition undo[OT_UNDO_CAPACITY];
    uint8_t undo_head, undo_count;
    OtBoardAction board_action;
    uint8_t edit_cell, edit_before, edit_after;
} OtMatch;

void ot_match_init(OtMatch *match);
void ot_match_set_standby(OtMatch *match, uint8_t standby);
/* The completed round keeps its original mode for display and archiving. */
OtMode ot_match_active_mode(const OtMatch *match);
/* Returns true when the computer moves or the timer settles the round. */
uint8_t ot_match_tick(OtMatch *match, uint32_t now);
uint8_t ot_match_computer_turn(const OtMatch *match);
uint8_t ot_match_external_turn(const OtMatch *match);
uint8_t ot_match_winner(const OtMatch *match);
uint8_t ot_match_can_undo(const OtMatch *match);
/* One unit represents half a point. */
unsigned ot_match_score_half(const OtMatch *match);
uint8_t ot_match_move(OtMatch *match, uint8_t row, uint8_t col);
uint8_t ot_match_ai_move(OtMatch *match, uint8_t row, uint8_t col);
uint8_t ot_match_control(OtMatch *match, OtControl action, uint32_t value, uint32_t seconds);
uint8_t ot_match_edit(OtMatch *match, uint8_t row, uint8_t col, uint8_t piece);

#endif
