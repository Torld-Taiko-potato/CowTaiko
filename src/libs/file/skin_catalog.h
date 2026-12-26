#pragma once

#include <array>

namespace cowtaiko {

// CowTaiko's only skin is PyTaikoGreen. YataiDONNijiiro files may still be on
// disk but are never offered as a choice and are not downloaded. Installed
// skins are not update-checked unless opted in via config.
inline constexpr const char* kCowTaikoSkin = "PyTaikoGreen";
struct RequiredSkin {
    const char* name;
    const char* url;
    const char* parent; // "" for none
};

inline constexpr std::array<RequiredSkin, 1> kRequiredSkins{{
    {"PyTaikoGreen", "https://ese.tjadataba.se/Yonokid/PyTaikoGreen", ""},
}};

} // namespace cowtaiko
