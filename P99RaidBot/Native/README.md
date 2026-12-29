# libdave 1.2.2

Discord requires its end-to-end encryption library, libdave, for voice. These are the official x64 builds from
https://github.com/discord/libdave/releases/tag/v1.2.2/cpp

**Don't upgrade this on its own.** libdave 1.3.0 changed functions that Discord.Net 3.20.2 calls, so check that
a newer Discord.Net supports a newer libdave first, and update them together.

The Linux build needs glibc 2.38 or newer (Ubuntu 24.04 or later).
