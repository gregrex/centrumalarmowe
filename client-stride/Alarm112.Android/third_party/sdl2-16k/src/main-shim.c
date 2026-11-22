/* Glue for the SDL2 Android app entry point.
   Reproduces the exported contract of the prebuilt libmain.so that came from
   the Silk.NET.Windowing.SDL AAR (SDL_main, sdSetMain, CurrentMain) so
   SDLActivity.nativeRunMain("libmain.so", "SDL_main") keeps resolving.
   Built against a locally rebuilt libSDL2.so with 16 KB ELF alignment. */

typedef int (*alarm112_main_func)(int argc, char **argv);

alarm112_main_func CurrentMain = 0;

void sdSetMain(alarm112_main_func fn)
{
    CurrentMain = fn;
}

int SDL_main(int argc, char **argv)
{
    if (!CurrentMain) {
        return -1;
    }
    CurrentMain(argc, argv);
    return 0;
}
