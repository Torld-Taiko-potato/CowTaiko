#pragma once

#include <string>

// Overlay pills for CowTaiko unlocks, drawn code-side over song select /
// result the same way as cowtaiko::draw_mode_overlay, so skins need no
// changes. Logic lives in cowtaiko_unlock.h.
namespace cowtaiko {

    // "Cowコイン ○○" plus the current title when one is earned, under the
    // mode pill at the top-left.
    void draw_coin_title_overlay();

    // Centered pill near the bottom of song select explaining why the song
    // under the cursor is locked and how to unlock it.
    void draw_lock_overlay(const std::string& condition_text);

    // Result-screen pill: coins granted by the play and any new titles.
    void draw_grant_overlay(int amount, int balance, const std::string& new_titles_text);

} // namespace cowtaiko
