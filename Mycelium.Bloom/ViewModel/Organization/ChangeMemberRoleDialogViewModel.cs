// ------------------------------------------------------------------------------------------------
// <copyright file="ChangeMemberRoleDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Linq;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Gives a member of the organization another organization role and tells who listens which member it is, with the new
    /// role. A refusal keeps the dialog open; the one that the last administrator rule raises resets the role to the current
    /// one.
    /// </summary>
    public sealed partial class ChangeMemberRoleDialogViewModel : FormDialogViewModelBase<OrganizationMember>, IChangeMemberRoleDialogViewModel
    {
        /// <summary>
        /// The error shown for a failure or a refusal other than a conflict, whose description the user cannot act on.
        /// </summary>
        private static readonly Error RoleChangeFailed = Error.Unexpected(ErrorCodes.Unavailable, "The role could not be changed. Try again later.");

        /// <summary>
        /// Gives the role.
        /// </summary>
        private readonly IOrganizationMemberService memberService;

        /// <summary>
        /// Receives the failure and the refusals.
        /// </summary>
        private readonly ILogger<ChangeMemberRoleDialogViewModel> logger;

        /// <summary>
        /// The identifier of the organization whose member changes.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeMemberRoleDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization of the page.</param>
        /// <param name="memberService">The service that gives the role.</param>
        /// <param name="logger">The logger that receives a failure.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public ChangeMemberRoleDialogViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, ILogger<ChangeMemberRoleDialogViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(memberService);
            ArgumentNullException.ThrowIfNull(logger);

            this.memberService = memberService;
            this.logger = logger;
            this.organizationId = context.Organization.Id;
            this.OrganizationName = context.Organization.Name;
            this.OpenCommand = ReactiveCommand.Create<MemberRowViewModel>(this.Open);
            this.SaveCommand = ReactiveCommand.CreateFromTask(this.SaveAsync, this.WhenAnyValue(model => model.CanSave));
            this.Disposables.AddRange([this.OpenCommand, this.SaveCommand]);
            this.Disposables.Add(this.WhenAnyValue(model => model.Member, model => model.Role, model => model.IsBusy, (member, role, busy) => member is not null && EffectiveRole(member.Role) != role && !busy).Subscribe(canSave => this.CanSave = canSave));
            this.Disposables.Add(Observable.Merge(this.OpenCommand.ThrownExceptions, this.SaveCommand.ThrownExceptions).Subscribe(this.LogChangeFailure));
        }

        /// <inheritdoc />
        public MemberRowViewModel Member
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public string OrganizationName { get; }

        /// <inheritdoc />
        public OrganizationMembershipRole Role
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public bool CanSave
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public IObservable<OrganizationMember> RoleChanged => this.Results;

        /// <inheritdoc />
        public ReactiveCommand<MemberRowViewModel, RxVoid> OpenCommand { get; }

        /// <inheritdoc />
        public ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }

        /// <inheritdoc />
        protected override bool CanSubmit => this.CanSave;

        /// <inheritdoc />
        protected override void HandleRefusal(Error error)
        {
            this.LogChangeError(error.Code);

            if (error.Type == ErrorType.Conflict)
            {
                this.Role = EffectiveRole(this.Member.Role) ?? this.Role;
            }
            else
            {
                this.Errors = [RoleChangeFailed];
            }
        }

        /// <summary>
        /// Gives the role that the dialog offers for an organization role: the Owner holds the rights of an Organization
        /// Administrator, so the dialog starts on that card and saving it again changes nothing.
        /// </summary>
        /// <param name="role">The organization role of the member.</param>
        /// <returns>The role of the dialog, or <see langword="null" /> for an Outside Collaborator.</returns>
        private static OrganizationMembershipRole? EffectiveRole(OrganizationMembershipRole? role)
        {
            return role == OrganizationMembershipRole.Owner ? OrganizationMembershipRole.Administrator : role;
        }

        /// <summary>
        /// Logs the failure to change the role of a member.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The role of the member could not be changed.")]
        private partial void LogChangeFailure(Exception exception);

        /// <summary>
        /// Logs the error code of a refused role change.
        /// </summary>
        /// <param name="code">The code of the error.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The role change was refused: {Code}.")]
        private partial void LogChangeError(string code);

        /// <summary>
        /// Remembers the member, starts from their current role, clears the previous refusal and opens the dialog.
        /// </summary>
        /// <param name="member">The row of the member.</param>
        private void Open(MemberRowViewModel member)
        {
            ArgumentNullException.ThrowIfNull(member);

            this.Member = member;
            this.Role = EffectiveRole(member.Role) ?? throw new InvalidOperationException("An Outside Collaborator holds no organization role.");
            this.Errors = [];
            this.IsOpen = true;
        }

        /// <summary>
        /// Gives the role to the member.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the role is changed or refused.</returns>
        private Task SaveAsync(CancellationToken cancellationToken)
        {
            return this.SubmitAsync(token => this.memberService.ChangeRoleAsync(this.organizationId, this.Member.User.Id, this.Role, token), this.LogChangeFailure, cancellationToken);
        }
    }
}
