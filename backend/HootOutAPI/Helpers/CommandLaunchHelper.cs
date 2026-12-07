using FluentValidation;
using HootOut.Contracts.Common.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace HootOut.HootOutAPI.Helpers
{
    public static class CommandLaunchHelper
    {
        public static ActionResult Launch<T>(
            ILogger logger,
            Func<T> action,
            Func<object, ActionResult> badRequest,
            Func<object, ActionResult> internalError
            )
        {
            try
            {
                var result = action.Invoke();
                return new OkObjectResult(result);
            }
            catch (ValidationException ex)
            {
                return ValidationResponse(logger, badRequest, ex);
            }
            catch (ForbiddenException ex)
            {
                return ForbiddenResponse(logger, ex);
            }
            catch (Exception ex)
            {
                return ExceptionResponse(logger, internalError, ex);
            }
        }

        public static ActionResult Launch<T, Y>(
            ILogger logger,
            Action action,
            Func<object, ActionResult> badRequest,
            Func<object, ActionResult> internalError
            )
        {
            try
            {
                action.Invoke();
            }
            catch (ValidationException ex)
            {
                return ValidationResponse(logger, badRequest, ex);
            }
            catch (ForbiddenException ex)
            {
                return ForbiddenResponse(logger, ex);
            }
            catch (Exception ex)
            {
                return ExceptionResponse(logger, internalError, ex);
            }

            return new OkResult();
        }

        public static async Task<ActionResult> LaunchAsync<T>(
            ILogger logger,
            Func<Task<T>> action,
            Func<object, ActionResult> badRequest,
            Func<object, ActionResult> internalError
            )
        {
            try
            {
                var result = await action();
                return new OkObjectResult(result);
            }
            catch (ValidationException ex)
            {
                return ValidationResponse(logger, badRequest, ex);
            }
            catch (ForbiddenException ex)
            {
                return ForbiddenResponse(logger, ex);
            }
            catch (Exception ex)
            {
                return ExceptionResponse(logger, internalError, ex);
            }
        }

        public static async Task<ActionResult> LaunchAsync(
            ILogger logger,
            Func<Task> action,
            Func<object, ActionResult> badRequest,
            Func<object, ActionResult> internalError
            )
        {
            try
            {
                await action();
            }
            catch (ValidationException ex)
            {
                return ValidationResponse(logger, badRequest, ex);
            }
            catch (ForbiddenException ex)
            {
                return ForbiddenResponse(logger, ex);
            }
            catch (Exception ex)
            {
                return ExceptionResponse(logger, internalError, ex);
            }
            return new OkResult();
        }

        private static ActionResult ExceptionResponse(ILogger logger, Func<object, ActionResult> internalError, Exception ex)
        {
            logger.LogError(ex, "Internal Server Error {Message}", ex.Message);
            return internalError("Internal Server Error");
        }

        private static ActionResult ValidationResponse(ILogger logger, Func<object, ActionResult> badRequest, ValidationException ex)
        {
            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation("Validation Exception: {Message}", ex.Message);
            return badRequest(ex.Message);
        }

        private static ObjectResult ForbiddenResponse(ILogger logger, ForbiddenException ex)
        {
            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation(ex, "Forbidden Exception");
            return new ObjectResult(new { Message = ex.Message })
            {
                StatusCode = StatusCodes.Status403Forbidden,
            };
        }
    }
}
