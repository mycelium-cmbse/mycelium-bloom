// ------------------------------------------------------------------------------------------------
// <copyright file="MembersViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using DynamicData;

    using ErrorOr;

    using Mycelium.Bloom.Core.Organization;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Loads the people of the organization of the page once and holds them, with the failure of the load. The people live
    /// in a source list that others can subscribe to or add to, and the rows mirror it. An account that may invite members
    /// also gets the pending invitations of the organization, and an account that may change roles gets the dialog that does.
    /// </summary>
    public sealed partial class MembersViewModel : ListLoadingViewModel<MemberRowViewModel, Guid>, IMembersViewModel
    {
        /// <summary>
        /// The identifier of the organization whose people are listed.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// Provides the people.
        /// </summary>
        private readonly IOrganizationMemberService memberService;

        /// <summary>
        /// Provides the current time, from which the last activity of each person is told.
        /// </summary>
        private readonly TimeProvider timeProvider;

        /// <summary>
        /// Tells whether the current account may change the roles of the members, which gives each row its Change role entry.
        /// </summary>
        private readonly bool canChangeRoles;

        /// <summary>
        /// Initializes a new instance of the <see cref="MembersViewModel" /> class and starts loading the people.
        /// </summary>
        /// <param name="context">The context of the organization whose people are listed, which is ready.</param>
        /// <param name="memberService">The service that provides the people.</param>
        /// <param name="invitationsFactory">The factory of the pending invitations block, called for an account that may invite.</param>
        /// <param name="timeProvider">The provider of the current time.</param>
        /// <param name="logger">The logger that receives a failure to load the people or of a command.</param>
        /// <param name="createChangeRoleDialog">The factory of the dialog that changes a role, called for an account that may change roles.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public MembersViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, Func<IPendingInvitationsViewModel> invitationsFactory, TimeProvider timeProvider, ILogger<MembersViewModel> logger, Func<IChangeMemberRoleDialogViewModel> createChangeRoleDialog)
            : base("members", logger, row => row.User.Id)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(memberService);
            ArgumentNullException.ThrowIfNull(invitationsFactory);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(createChangeRoleDialog);

            this.organizationId = context.Organization.Id;
            this.memberService = memberService;
            this.timeProvider = timeProvider;
            this.CanInviteMembers = context.Capabilities is { CanInviteMembers: true };
            this.CanViewOutsideCollaborators = context.Capabilities is { CanViewOutsideCollaborators: true };
            this.canChangeRoles = context.Capabilities is { CanChangeMemberRoles: true };
            this.CopyEmailCommand = ReactiveCommand.CreateFromObservable<MemberRowViewModel, RxVoid>(row => this.CopyEmail.Handle(row.User.Email));
            this.Disposables.AddRange([this.CopyEmailCommand, this.CopyEmailCommand.ThrownExceptions.Subscribe(exception => LogCopyFailure(logger, exception))]);

            if (this.CanInviteMembers)
            {
                this.Invitations = invitationsFactory();
                this.Disposables.Add(this.Invitations);
            }

            if (this.canChangeRoles)
            {
                this.ChangeRole = this.AttachDialog<IChangeMemberRoleDialogViewModel, OrganizationMember>(createChangeRoleDialog, this.ShowChanged);
            }

            this.BeginLoad();
        }

        /// <summary>
        /// Gets every person that the account may see, which a later ViewModel can subscribe to or add to.
        /// </summary>
        public ISourceList<MemberRowViewModel> Members => this.Source;

        /// <summary>
        /// Gets the pending invitations of the organization, or <see langword="null" /> when the current account may not invite
        /// members.
        /// </summary>
        public IPendingInvitationsViewModel Invitations { get; }

        /// <summary>
        /// Gets the dialog that changes the role of a member, or <see langword="null" /> when the current account may not change
        /// roles.
        /// </summary>
        public IChangeMemberRoleDialogViewModel ChangeRole { get; }

        /// <summary>
        /// Gets the request to copy an email address to the clipboard, which the view answers by copying it and telling the user
        /// whether it worked.
        /// </summary>
        public Interaction<string, RxVoid> CopyEmail { get; } = new();

        /// <summary>
        /// Gets the command that asks the view to copy the email address of the person of a row.
        /// </summary>
        public ReactiveCommand<MemberRowViewModel, RxVoid> CopyEmailCommand { get; }

        /// <summary>
        /// Gets a value indicating whether the current account may invite members.
        /// </summary>
        public bool CanInviteMembers { get; }

        /// <summary>
        /// Gets a value indicating whether the current account may see the Outside Collaborators of the organization.
        /// </summary>
        public bool CanViewOutsideCollaborators { get; }

        /// <summary>
        /// Gets the people of the organization as rows, in the order the service returns them, told from one current time.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>The rows, or the errors of the service.</returns>
        protected override async Task<ErrorOr<IReadOnlyList<MemberRowViewModel>>> LoadRowsAsync(CancellationToken cancellationToken)
        {
            var result = await this.memberService.GetMembersAsync(this.organizationId, cancellationToken);
            var now = this.timeProvider.GetUtcNow();

            return result.Then(members => (IReadOnlyList<MemberRowViewModel>)[.. members.Select(member => new MemberRowViewModel(member, this.organizationId, now, this.canChangeRoles, this.BuildActions))]);
        }

        /// <summary>
        /// Logs that an email address could not be copied, because no view answered the request.
        /// </summary>
        /// <param name="logger">The logger.</param>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The email address could not be copied.")]
        private static partial void LogCopyFailure(ILogger logger, Exception exception);

        /// <summary>
        /// Builds the entries of the menu of a row: Change role only when the account may change the role of the person, and
        /// Copy email for every row.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The entries.</returns>
        private List<RowAction<MemberRowViewModel>> BuildActions(MemberRowViewModel row)
        {
            List<RowAction<MemberRowViewModel>> actions = [];

            if (row.CanChangeRole && this.ChangeRole is not null)
            {
                actions.Add(new("Change role…", true, false, this.ChangeRole.OpenCommand));
            }

            actions.Add(new("Copy email", true, false, this.CopyEmailCommand));
            return actions;
        }

        /// <summary>
        /// Replaces the row of the member of the dialog by a row with the new role, in the same place.
        /// </summary>
        /// <param name="changed">The membership with the new role.</param>
        private void ShowChanged(OrganizationMember changed)
        {
            this.ReplaceRow(new MemberRowViewModel(this.ChangeRole.Subject.User, changed, this.timeProvider.GetUtcNow(), this.canChangeRoles, this.BuildActions));
        }
    }
}
