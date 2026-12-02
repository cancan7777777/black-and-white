#include "ot_match.h"
#include <string.h>

static uint32_t next_revision(uint32_t revision)
{
    return revision == UINT32_MAX ? 1u : revision + 1u;
}

static void new_round(OtMatch *m)
{
    uint32_t revision = next_revision(m->game.revision);
    ot_init(&m->game);
    m->game.revision = revision;
    m->round = next_revision(m->round);
    m->phase = m->before_edit = OT_RUNNING;
    m->result = OT_RESULT_NONE;
    m->edited = 0u;
    m->undo_head = m->undo_count = 0u;
    m->board_action = OT_ACTION_NONE;
    m->computer_wait_ms = ot_match_computer_turn(m) ? OT_COMPUTER_DELAY_MS : 0u;
    m->elapsed_ms = 0u;
    m->remaining_ms[0] = m->remaining_ms[1] = m->mode == OT_TIMED ? (uint32_t)m->limit_seconds * 1000u : 0u;
}

void ot_match_init(OtMatch *m)
{
    memset(m, 0, sizeof(*m));
    m->player_side = OT_BLACK;
    m->limit_seconds = OT_DEFAULT_SECONDS;
    new_round(m);
}

OtMode ot_match_active_mode(const OtMatch *m)
{
    if (m->result == OT_RESULT_WIN || m->result == OT_RESULT_OVER) return OT_CASUAL;
    return m->mode;
}

static void clear_scores(OtMatch *m)
{
    m->total = 0u;
    m->total_half_point = 0u;
    m->losses = 0u;
    m->stage = m->mode == OT_CHALLENGE ? 1u : 0u;
}

unsigned ot_match_score_half(const OtMatch *m)
{
    unsigned multiplier = m->mode == OT_CHALLENGE ? m->stage : 2u;
    if (m->phase == OT_FINISHED && m->result == OT_RESULT_EXIT) return 0u;
    return (m->player_side == OT_WHITE ? m->game.white : m->game.black) * multiplier;
}

static void finish(OtMatch *m, OtResult reason)
{
    unsigned score_half;
    m->phase = OT_FINISHED;
    m->result = reason;
    m->game.status = OT_OVER;
    m->game.turn = 0u;
    if (reason == OT_RESULT_EXIT) return;

    score_half = m->total_half_point + ot_match_score_half(m);
    if (m->total <= UINT32_MAX - score_half / 2u) {
        m->total += score_half / 2u;
        m->total_half_point = (uint8_t)(score_half % 2u);
    } else {
        m->total = UINT32_MAX;
        m->total_half_point = 0u;
    }
    if (m->mode != OT_CHALLENGE) return;

    m->losses = (m->player_side == OT_WHITE ? m->game.white < m->game.black : m->game.black < m->game.white)
        ? (uint8_t)(m->losses + 1u) : 0u;
    if (m->total >= OT_WIN_SCORE) m->result = OT_RESULT_WIN;
    else if (m->losses == 2u || m->stage == OT_CHALLENGE_STAGES) m->result = OT_RESULT_OVER;
}

uint8_t ot_match_winner(const OtMatch *m)
{
    if (m->phase != OT_FINISHED || m->result == OT_RESULT_NONE || m->result == OT_RESULT_EXIT)
        return OT_EMPTY;
    if (m->result == OT_RESULT_TIME) {
        int black_expired = m->remaining_ms[0] == 0u;
        int white_expired = m->remaining_ms[1] == 0u;
        if (black_expired == white_expired) return OT_EMPTY;
        return black_expired ? OT_WHITE : OT_BLACK;
    }
    if (m->game.black == m->game.white) return OT_EMPTY;
    return m->game.black > m->game.white ? OT_BLACK : OT_WHITE;
}

void ot_match_set_standby(OtMatch *m, uint8_t standby)
{
    if (m->standby == standby) return;
    m->standby = standby;
    m->board_action = OT_ACTION_NONE;
    if (standby) {
        if (m->phase != OT_FINISHED) finish(m, OT_RESULT_EXIT);
        m->game.revision = next_revision(m->game.revision);
    } else {
        m->mode = OT_CASUAL;
        m->player_side = OT_BLACK;
        clear_scores(m);
        new_round(m);
    }
}

uint8_t ot_match_computer_turn(const OtMatch *m)
{
    return (uint8_t)(m->mode == OT_CHALLENGE && m->phase == OT_RUNNING && m->game.turn == 3u - m->player_side);
}

uint8_t ot_match_external_turn(const OtMatch *m)
{
    return (uint8_t)(m->mode == OT_EXTERNAL_AI && m->phase == OT_RUNNING && m->game.turn == 3u - m->player_side);
}

static void remember_board(OtMatch *m, const OtGame *game, uint8_t was_edit)
{
    m->undo[m->undo_head].game = *game;
    m->undo[m->undo_head].was_edit = was_edit;
    m->undo_head = (uint8_t)((m->undo_head + 1u) % OT_UNDO_CAPACITY);
    if (m->undo_count < OT_UNDO_CAPACITY) ++m->undo_count;
}

uint8_t ot_match_can_undo(const OtMatch *m)
{
    return (uint8_t)(!m->standby && m->phase != OT_FINISHED && m->undo_count != 0u);
}

static unsigned previous_board(unsigned index)
{
    return (index + OT_UNDO_CAPACITY - 1u) % OT_UNDO_CAPACITY;
}

static uint8_t undo_board(OtMatch *m)
{
    unsigned index, count = 1u;
    uint32_t revision = m->game.revision;
    uint8_t computer = (uint8_t)(m->mode == OT_CHALLENGE || m->mode == OT_EXTERNAL_AI);
    uint8_t computer_side = (uint8_t)(3u - m->player_side);
    const OtUndoPosition *last;
    if (!ot_match_can_undo(m)) return 0u;
    index = previous_board(m->undo_head);
    last = &m->undo[index];
    if (computer && !last->was_edit && last->game.turn == computer_side && m->undo_count >= 2u) {
        unsigned previous = previous_board(index);
        const OtUndoPosition *entry = &m->undo[previous];
        if (!entry->was_edit && entry->game.turn == m->player_side) {
            index = previous;
            count = 2u;
        }
    }
    m->game = m->undo[index].game;
    m->game.revision = next_revision(revision);
    m->undo_head = (uint8_t)index;
    m->undo_count = (uint8_t)(m->undo_count - count);
    m->board_action = OT_ACTION_UNDO;
    m->computer_wait_ms = OT_COMPUTER_DELAY_MS;
    /* Let the player resume if undo restores only a computer turn. */
    if (computer && m->game.turn == computer_side) {
        if (m->phase == OT_RUNNING) m->phase = OT_PAUSED;
        if (m->phase == OT_EDITING) m->before_edit = OT_PAUSED;
    }
    return 1u;
}

static uint8_t apply_move(OtMatch *m, uint8_t row, uint8_t col)
{
    OtGame before = m->game;
    if (!ot_move(&m->game, row, col)) return 0u;
    remember_board(m, &before, 0u);
    m->board_action = OT_ACTION_NONE;
    if (m->game.revision == 0u) m->game.revision = 1u;
    if (m->game.status == OT_OVER) finish(m, OT_RESULT_BOARD);
    m->computer_wait_ms = ot_match_computer_turn(m) ? OT_COMPUTER_DELAY_MS : 0u;
    return 1u;
}

static int corner(uint8_t row, uint8_t col)
{
    return (row == 0u || row == 7u) && (col == 0u || col == 7u);
}

static unsigned greedy_move(const OtGame *game)
{
    OtGame candidate;
    unsigned square, best = 64u, best_white = 0u;
    for (square = 0u; square < 64u; ++square) {
        uint8_t row = (uint8_t)(square / 8u), col = (uint8_t)(square % 8u);
        candidate = *game;
        if (!ot_move(&candidate, row, col)) continue;
        if (corner(row, col)) return square;
        if (candidate.white > best_white) {
            best = square;
            best_white = candidate.white;
        }
    }
    return best;
}

/* Scores are from White's perspective. A terminal result outweighs positional terms. */
static int position_value(const OtGame *game)
{
    static const unsigned corners[] = {0u, 7u, 56u, 63u};
    static const unsigned diagonals[] = {9u, 14u, 49u, 54u};
    unsigned square, i;
    int discs = (int)game->white - game->black;
    int score = discs * (game->white + game->black < 48 ? 1 : 3);
    if (game->status == OT_OVER)
        return discs > 0 ? 1000 + discs : discs < 0 ? -1000 + discs : 0;

    for (i = 0u; i < 4u; ++i) {
        uint8_t piece = game->board[corners[i]];
        if (piece == OT_WHITE) score += 32;
        else if (piece == OT_BLACK) score -= 32;
        else if (game->board[diagonals[i]] == OT_WHITE) score -= 12;
        else if (game->board[diagonals[i]] == OT_BLACK) score += 12;
    }
    for (square = 0u; square < 64u; ++square) {
        uint8_t row = (uint8_t)(square / 8u), col = (uint8_t)(square % 8u);
        if (game->board[square] != OT_EMPTY) continue;
        if (ot_legal(game, row, col, OT_WHITE)) score += 4;
        if (ot_legal(game, row, col, OT_BLACK)) score -= 4;
    }
    return score;
}

enum { PRACTICE_DISC_TARGET = 46 };

static int practice_reply_cost(const OtGame *game)
{
    OtGame reply;
    unsigned square, replies = 0u, early_finishes = 0u, black_total = 0u;
    if (game->status == OT_OVER) return 0;
    for (square = 0u; square < 64u; ++square) {
        reply = *game;
        if (!ot_move(&reply, (uint8_t)(square / 8u), (uint8_t)(square % 8u))) continue;
        ++replies;
        black_total += reply.black;
        if (reply.status == OT_OVER && reply.black < PRACTICE_DISC_TARGET) ++early_finishes;
    }
    if (replies == 0u) return 0;
    return (int)(800u * early_finishes / replies) - (int)(4u * black_total / replies);
}

static unsigned practice_move(const OtGame *game, unsigned stage)
{
    struct { int16_t score; uint8_t square; } choices[64];
    OtGame candidate;
    unsigned square, count = 0u, playable = 0u;
    for (square = 0u; square < 64u; ++square) {
        unsigned slot;
        int score, closes_early;
        candidate = *game;
        if (!ot_move(&candidate, (uint8_t)(square / 8u), (uint8_t)(square % 8u))) continue;
        /* Leave scoring opportunities before the strongest opponent in stage four. */
        closes_early = candidate.status == OT_OVER && candidate.black < PRACTICE_DISC_TARGET;
        score = position_value(&candidate) + practice_reply_cost(&candidate) + (closes_early ? 4000 : 0);
        if (!closes_early) ++playable;
        slot = count++;
        while (slot > 0u && score < choices[slot - 1u].score) {
            choices[slot] = choices[slot - 1u];
            --slot;
        }
        choices[slot].score = (int16_t)score;
        choices[slot].square = (uint8_t)square;
    }
    if (count == 0u) return 64u;
    if (playable != 0u) count = playable;
    /* Rank from White's weakest move toward its strongest as the stages progress. */
    return choices[((count - 1u) * (stage - 1u) + 3u) / 6u].square;
}

enum { SEARCH_BOUND = 2000, SEARCH_NODES = 256 };

static int search_position(const OtGame *game, unsigned plies, int alpha, int beta,
    unsigned *nodes_left, unsigned *best_move)
{
    OtGame candidate;
    unsigned square;
    int white = game->turn == OT_WHITE;
    int best = white ? -SEARCH_BOUND : SEARCH_BOUND;
    --*nodes_left;
    if (plies == 0u || game->status == OT_OVER) return position_value(game);

    for (square = 0u; square < 64u && *nodes_left != 0u; ++square) {
        int score;
        candidate = *game;
        if (!ot_move(&candidate, (uint8_t)(square / 8u), (uint8_t)(square % 8u))) continue;
        score = search_position(&candidate, plies - 1u, alpha, beta, nodes_left, NULL);
        if (white ? score > best : score < best) {
            best = score;
            if (best_move != NULL) *best_move = square;
        }
        if (white && best > alpha) alpha = best;
        if (!white && best < beta) beta = best;
        if (alpha >= beta) break;
    }
    return best;
}

static uint8_t play_computer_move(OtMatch *m)
{
    unsigned best;
    OtGame position = m->game;
    if (m->player_side == OT_WHITE) {
        unsigned square;
        /* Normalize to the same White search used when the player controls Black. */
        position.turn = OT_WHITE;
        position.black = m->game.white;
        position.white = m->game.black;
        for (square = 0u; square < 64u; ++square)
            if (position.board[square] != OT_EMPTY) position.board[square] = (uint8_t)(3u - position.board[square]);
    }
    if (m->stage > 0u && m->stage < OT_CHALLENGE_STAGES) best = practice_move(&position, m->stage);
    else {
        unsigned depth, nodes_left = SEARCH_NODES;
        best = greedy_move(&position);
        /* Keep the last completed search if the next depth exhausts the budget. */
        for (depth = 1u; depth < m->stage && best < 64u && nodes_left != 0u; ++depth) {
            unsigned move = best;
            (void)search_position(&position, depth, -SEARCH_BOUND, SEARCH_BOUND, &nodes_left, &move);
            if (nodes_left != 0u) best = move;
        }
    }
    if (best < 64u) return apply_move(m, (uint8_t)(best / 8u), (uint8_t)(best % 8u));

    m->game.revision = next_revision(m->game.revision);
    finish(m, OT_RESULT_BOARD);
    return 1u;
}

uint8_t ot_match_tick(OtMatch *m, uint32_t now)
{
    uint32_t delta = m->clock_seen ? now - m->clock_ms : 0u;
    m->clock_seen = 1u;
    m->clock_ms = now;
    if (m->phase != OT_RUNNING) return 0u;
    if (m->mode == OT_TIMED) {
        uint32_t *remaining = &m->remaining_ms[m->game.turn == OT_WHITE ? 1u : 0u];
        if (delta >= *remaining) {
            m->elapsed_ms += *remaining;
            *remaining = 0u;
            m->board_action = OT_ACTION_NONE;
            m->game.revision = next_revision(m->game.revision);
            finish(m, OT_RESULT_TIME);
            return 1u;
        }
        *remaining -= delta;
    }
    if (m->elapsed_ms <= UINT32_MAX - delta) m->elapsed_ms += delta;
    else m->elapsed_ms = UINT32_MAX;
    if (ot_match_computer_turn(m)) {
        if (delta >= m->computer_wait_ms) return play_computer_move(m);
        m->computer_wait_ms -= (uint16_t)delta;
    }
    return 0u;
}

uint8_t ot_match_move(OtMatch *m, uint8_t row, uint8_t col)
{
    if (m->phase != OT_RUNNING || ot_match_computer_turn(m) || ot_match_external_turn(m)) return 0u;
    return apply_move(m, row, col);
}

uint8_t ot_match_ai_move(OtMatch *m, uint8_t row, uint8_t col)
{
    if (!ot_match_external_turn(m)) return 0u;
    return apply_move(m, row, col);
}

uint8_t ot_match_control(OtMatch *m, OtControl action, uint32_t value, uint32_t seconds)
{
    if (m->standby) return 0u;
    switch (action) {
    case OT_UNDO:
        return undo_board(m);
    case OT_START:
    case OT_RESTART:
        if (action == OT_START && m->phase != OT_FINISHED) return 0u;
        if (m->phase == OT_FINISHED) {
            m->mode = ot_match_active_mode(m);
            if (m->mode == OT_CASUAL) m->player_side = OT_BLACK;
            if (m->result == OT_RESULT_WIN || m->result == OT_RESULT_OVER || m->result == OT_RESULT_EXIT)
                clear_scores(m);
            else if (m->mode == OT_CHALLENGE)
                ++m->stage;
        }
        new_round(m);
        return 1u;
    case OT_SET_MODE:
        if ((value > OT_TIMED && value != OT_EXTERNAL_AI) || seconds == 0u || seconds > OT_MAX_SECONDS) return 0u;
        if (m->mode != (OtMode)value) m->player_side = OT_BLACK;
        m->mode = (OtMode)value;
        m->limit_seconds = (uint16_t)seconds;
        clear_scores(m);
        new_round(m);
        return 1u;
    case OT_SIDE:
        if ((m->mode != OT_CHALLENGE && m->mode != OT_EXTERNAL_AI) ||
            (value != OT_BLACK && value != OT_WHITE) || seconds != 0u || value == m->player_side) return 0u;
        m->player_side = (uint8_t)value;
        clear_scores(m);
        new_round(m);
        return 1u;
    case OT_PAUSE:
        if (m->phase != OT_RUNNING) return 0u;
        m->phase = OT_PAUSED;
        break;
    case OT_RESUME:
        if (m->phase != OT_PAUSED) return 0u;
        m->phase = OT_RUNNING;
        if (!ot_has_move(&m->game, m->game.turn)) finish(m, OT_RESULT_BOARD);
        break;
    case OT_END:
        if (m->phase == OT_FINISHED) return 0u;
        finish(m, OT_RESULT_EXIT);
        break;
    case OT_TOGGLE_EDIT:
        if (m->phase == OT_FINISHED) return 0u;
        if (m->phase == OT_EDITING) {
            m->phase = m->before_edit;
            if (m->phase == OT_RUNNING && !ot_has_move(&m->game, m->game.turn))
                finish(m, OT_RESULT_BOARD);
        } else {
            m->before_edit = m->phase;
            m->phase = OT_EDITING;
        }
        break;
    default:
        return 0u;
    }
    m->board_action = OT_ACTION_NONE;
    m->game.revision = next_revision(m->game.revision);
    return 1u;
}

uint8_t ot_match_edit(OtMatch *m, uint8_t row, uint8_t col, uint8_t piece)
{
    uint8_t *cell;
    if (m->phase != OT_EDITING || row >= 8u || col >= 8u || piece > OT_WHITE) return 0u;
    cell = &m->game.board[row * 8u + col];
    if (*cell == piece) return 1u;
    remember_board(m, &m->game, 1u);
    m->board_action = OT_ACTION_EDIT;
    m->edit_cell = (uint8_t)(row * 8u + col);
    m->edit_before = *cell;
    m->edit_after = piece;
    m->game.black -= *cell == OT_BLACK;
    m->game.white -= *cell == OT_WHITE;
    *cell = piece;
    m->game.black += piece == OT_BLACK;
    m->game.white += piece == OT_WHITE;
    m->edited = 1u;
    m->game.revision = next_revision(m->game.revision);
    return 1u;
}
