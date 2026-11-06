// PROTOTYPE synthetic type. Deliberately no business code, attributes, factories or execution.
// This fixture tests host symbol identity, NOT IFSMNode conformance/runtime registration.
namespace Prototype.Nodes
{
    public sealed class BusinessQueryNode { } // Native Find Usages from DECLARATION here.
    public static class Usage
    {
        public static BusinessQueryNode Identity(BusinessQueryNode node) => node;
        // Native Find Usages from either TYPE USE above (not from variable 'node').
    }
}
namespace OtherNamespace
{
    public sealed class BusinessQueryNode { } // Negative: same simple name, different CLR identity.
}
