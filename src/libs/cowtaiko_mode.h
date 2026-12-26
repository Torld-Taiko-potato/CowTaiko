#pragma once

#include <filesystem>
#include <string>
#include <vector>

#include "file/config.h"

namespace fs = std::filesystem;

// CowTaiko song modes. Song select browses one mode's local folders at a time;
// F6 in song select cycles creative -> ESE -> official and the choice is saved
// in config.toml ([paths] song_mode plus the per-mode *_path / *_dan_path lists).
//
// ESE is read-only local reference: the folders the user fetched themselves
// (e.g. with ESEManager) are browsed as-is. CowTaiko never downloads or
// redistributes those charts; online_songs manifests remain a tja_path feature
// and are not applied to mode folders.
enum class CowTaikoMode {
    Creative,
    Ese,
    Official,
};

namespace cowtaiko {

    CowTaikoMode mode_from_string(const std::string& name);
    const char* mode_name(CowTaikoMode mode);  // config value: creative / ese / official
    const char* mode_label(CowTaikoMode mode); // display label (Japanese)
    CowTaikoMode next_mode(CowTaikoMode mode);

    CowTaikoMode current_mode(const Config& config);

    // Folders song select browses in this mode, and only those: another mode's
    // songs must not leak in through the bundled "Songs" root or tja_path.
    // Missing folders are skipped (with a log line); an empty/unset list falls
    // back to tja_path.
    std::vector<fs::path> song_paths(const Config& config, CowTaikoMode mode);
    std::vector<fs::path> active_song_paths(const Config& config);

    // Dan dojo folders for this mode (existing folders only, may be empty).
    std::vector<fs::path> dan_paths(const Config& config, CowTaikoMode mode);
    std::vector<fs::path> active_dan_paths(const Config& config);

    // Every folder the song library indexes at startup: tja_path plus all modes'
    // song and dan folders, so search / dan title lookup work after a switch
    // without rescanning. Existing folders only, de-duplicated.
    std::vector<fs::path> library_paths(const Config& config);

    // True when `path` is one of the mode's configured dan folders (or inside one).
    bool is_dan_path(const Config& config, CowTaikoMode mode, const fs::path& path);

    // Dan folders of every mode. Dan course songs are playable only from the
    // dojo, so song select excludes everything under these from its listing,
    // search and collections.
    std::vector<fs::path> all_dan_paths(const Config& config);
    bool is_any_dan_path(const Config& config, const fs::path& path);

    // True when `path` equals `root` or sits inside it (lexical, like the
    // configured folder spellings the navigator walks).
    bool path_within(const fs::path& path, const fs::path& root);

    // Nijiiro-style skins put the dan dojo on the entry mode list instead of a
    // song-select box. True when that entry board should show (and song select
    // hides its dojo box): Nijiiro skin, a mode that has dan folders (not ESE).
    bool dan_entry_board(const Config& config);

    // Small "mode label [F6]" pill drawn over song select / dan select.
    void draw_mode_overlay(const Config& config);

} // namespace cowtaiko
