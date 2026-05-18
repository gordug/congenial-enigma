using AuthApp.Contracts;
using Grpc.Core;

namespace AuthApp.Service.Services;

public sealed class DemoOperationsGrpcService : DemoOperations.DemoOperationsBase
{
    public override Task<JobReply> CreateJob(CreateJobRequest request, ServerCallContext context)
    {
        return Task.FromResult(new JobReply
        {
            JobId = $"job-{Guid.NewGuid():N}"[..16],
            Title = request.Title,
            Status = "Queued"
        });
    }

    public override Task<ReviewRequestReply> ReviewRequest(ReviewRequestRequest request, ServerCallContext context)
    {
        return Task.FromResult(new ReviewRequestReply
        {
            RequestId = request.RequestId,
            Status = request.Approved ? "Approved" : "Rejected",
            ReviewedBy = request.ReviewedByUserId
        });
    }

    public override Task<ReportReply> GetReport(GetReportRequest request, ServerCallContext context)
    {
        return Task.FromResult(new ReportReply
        {
            ReportName = request.ReportName,
            Summary = $"Mock report '{request.ReportName}' generated for {request.RequestedByUserId}.",
            Lines =
            {
                "Queued jobs: 4",
                "Approved requests: 7",
                "Rejected requests: 2"
            }
        });
    }
}
