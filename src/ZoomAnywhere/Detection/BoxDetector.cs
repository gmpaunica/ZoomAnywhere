using ZoomAnywhere.Core.Regions;

namespace ZoomAnywhere.Detection;

// Retained for callers of the 0.2 detector; all apps now share the shape detector.
public sealed class BoxDetector : IRegionDetector
{
    private readonly ShapeDetector shapes=new();
    public IReadOnlyList<RegionCandidate> Detect(DetectionFrame frame)=>shapes.Detect(frame);
}
