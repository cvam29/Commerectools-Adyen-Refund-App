namespace Refunds.Core.Abstractions;

/// <summary>
/// Generates the unique identity for a new refund saga. Abstracted so tests are
/// deterministic (the Infrastructure default uses a GUID).
/// </summary>
public interface IIdGenerator
{
    string NewId();
}
