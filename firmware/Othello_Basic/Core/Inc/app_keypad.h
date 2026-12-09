#ifndef APP_KEYPAD_H
#define APP_KEYPAD_H

#include <stdint.h>

static inline uint8_t app_keypad_button(unsigned scan_index)
{
    /* Each scan row follows the keycap order S1 through S16. */
    return (uint8_t)(scan_index + 1u);
}

#endif
