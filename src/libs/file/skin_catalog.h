#pragma once

#include <array>

namespace cowtaiko {

// CowTaiko ships with just these two skins: PyTaikoGreen (the base) and YataiDONNijiiro
// (which inherits from it). Startup checks that both are installed and downloads any
// that are missing; installed skins are not update-checked unless opted in via config.
struct RequiredSkin {
    const char* name;
    const char* url;
    const char* parent; // "" for none
};

inline constexpr std::array<RequiredSkin, 2> kRequiredSkins{{
    {"PyTaikoGreen", "https://ese.tjadataba.se/Yonokid/PyTaikoGreen", ""},
    {"YataiDONNijiiro", "https://ese.tjadataba.se/Yonokid/YataiDONNijiiro", "PyTaikoGreen"},
}};

} // namespace cowtaiko
