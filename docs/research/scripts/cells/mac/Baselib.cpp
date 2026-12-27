// The part of Unity's baselib that libil2cpp links to, for Linux. The editor carries baselib for x64 only, as a
// library without its source, so build.py compiles this for ARM64. Written from the comments in baselib's headers.
#include "Baselib.h"
#include "C/Baselib_DynamicLibrary.h"
#include "C/Baselib_ErrorState.h"
#include "C/Baselib_SystemSemaphore.h"
#include "C/Baselib_Thread.h"
#include "C/Baselib_Timer.h"

#include <dlfcn.h>
#include <limits.h>
#include <mach/mach.h>
#include <mach/semaphore.h>
#include <pthread.h>
#include <sched.h>
#include <stdio.h>
#include <time.h>
#include <unistd.h>

BASELIB_C_INTERFACE
{
    // One Mach semaphore, kept in the place that il2cpp gives.
    Baselib_SystemSemaphore_Handle Baselib_SystemSemaphore_CreateInplace(void* place)
    {
        semaphore_create(mach_task_self(), (semaphore_t*)place, SYNC_POLICY_FIFO, 0);
        return Baselib_SystemSemaphore_Handle { place };
    }
    void Baselib_SystemSemaphore_FreeInplace(Baselib_SystemSemaphore_Handle h) { semaphore_destroy(mach_task_self(), *(semaphore_t*)h.handle); }
    void Baselib_SystemSemaphore_Acquire(Baselib_SystemSemaphore_Handle h) { while (semaphore_wait(*(semaphore_t*)h.handle) == KERN_ABORTED) { } }
    bool Baselib_SystemSemaphore_TryTimedAcquire(Baselib_SystemSemaphore_Handle h, const uint32_t ms)
    {
        mach_timespec_t wait = { ms / 1000, (clock_res_t)(ms % 1000 * 1000000) };
        return semaphore_timedwait(*(semaphore_t*)h.handle, wait) == KERN_SUCCESS;
    }
    bool Baselib_SystemSemaphore_TryAcquire(Baselib_SystemSemaphore_Handle h) { return Baselib_SystemSemaphore_TryTimedAcquire(h, 0); }
    void Baselib_SystemSemaphore_Release(Baselib_SystemSemaphore_Handle h, const uint32_t count) { for (uint32_t i = 0; i < count; i++) semaphore_signal(*(semaphore_t*)h.handle); }

    Baselib_Thread_Id Baselib_Thread_GetCurrentThreadId(void) { return (Baselib_Thread_Id)pthread_mach_thread_np(pthread_self()); }

    void Baselib_Thread_YieldExecution(void)
    {
        sched_yield();
    }

    static Baselib_DynamicLibrary_Handle Opened(void* library, Baselib_ErrorState* errorState)
    {
        if (library != NULL)
            return Baselib_DynamicLibrary_Handle { (intptr_t)library };
        errorState->code = Baselib_ErrorCode_FailedToOpenDynamicLibrary;
        return Baselib_DynamicLibrary_Handle_Invalid;
    }

    Baselib_DynamicLibrary_Handle Baselib_DynamicLibrary_OpenUtf8(const char* pathnameUtf8, Baselib_ErrorState* errorState)
    {
        return Opened(pathnameUtf8 != NULL ? dlopen(pathnameUtf8, RTLD_NOW) : NULL, errorState);
    }

    Baselib_DynamicLibrary_Handle Baselib_DynamicLibrary_OpenProgramHandle(Baselib_ErrorState* errorState)
    {
        return Opened(dlopen(NULL, RTLD_NOW), errorState);
    }

    void* Baselib_DynamicLibrary_GetFunction(Baselib_DynamicLibrary_Handle handle, const char* functionName, Baselib_ErrorState* errorState)
    {
        void* function = dlsym((void*)handle.handle, functionName);
        if (function == NULL)
            errorState->code = Baselib_ErrorCode_FunctionNotFound;
        return function;
    }

    void Baselib_DynamicLibrary_Close(Baselib_DynamicLibrary_Handle handle)
    {
        if (handle.handle != Baselib_DynamicLibrary_Handle_Invalid.handle)
            dlclose((void*)handle.handle);
    }

    uint32_t Baselib_ErrorState_Explain(const Baselib_ErrorState* errorState, char buffer[], uint32_t bufferLen, Baselib_ErrorState_ExplainVerbosity)
    {
        return (uint32_t)snprintf(buffer, buffer != NULL ? bufferLen : 0, "baselib error %u", (unsigned)errorState->code) + 1;
    }
}
