using System;

// Silent probe used by 3-install-payload.ps1 to prove the payload loads in this app base.
// It only exists for the duration of the check and is deleted afterwards.
class Probe
{
    static void Main()
    {
        Console.WriteLine("probe ok, appdomain=" + AppDomain.CurrentDomain.FriendlyName);
    }
}
