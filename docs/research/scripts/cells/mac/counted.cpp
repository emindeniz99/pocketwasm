#include <libproc.h>
#include <sys/resource.h>
#include <unistd.h>
extern "C" int64_t counted(int32_t which)
{
    rusage_info_v6 r = {}; proc_pid_rusage(getpid(), RUSAGE_INFO_V6, (rusage_info_t*)&r);
    return which == 0 ? r.ri_instructions : which == 1 ? r.ri_cycles : r.ri_pcycles;
}
