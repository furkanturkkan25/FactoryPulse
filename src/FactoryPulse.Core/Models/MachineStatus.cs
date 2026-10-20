namespace FactoryPulse.Core.Models;

/// <summary>Overall machine state shown as a colour on SCADA / dashboard screens.</summary>
public enum MachineStatus
{
    Stopped = 0,
    Running = 1,
    Fault = 2,
}
