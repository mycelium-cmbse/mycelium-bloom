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
    /// also gets the pending invitations of the organization, and an account that may change roles or manage members gets the
    /// dialogs that do.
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
        /// Tells what the current account may do, from which each row derives its entries.
        /// </summary>
        private readonly MemberRights rights;

        /// <summary>
        /// Initializes a new instance of the <see cref="MembersViewModel" /> class and starts loading the people.
        /// </summary>
        /// <param name="context">The context of the organization whose people are listed, which is ready.</param>
        /// <param name="memberService">The service that provides the people.</param>
        /// <param name="invitationsFactory">The factory of the pending invitations block, called for an account that may invite.</param>
        /// <param name="timeProvider">The provider of the current time.</param>
        /// <param name="logger">The logger that receives a failure to load the people or of a command.</param>
        /// <param name="dialogs">The factories of the dialogs of the page, each called for an account that may use the dialog.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public MembersViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, Func<IPendingInvitationsViewModel> invitationsFactory, TimeProvider timeProvider, ILogger<MembersViewModel> logger, MemberDialogFactories dialogs)
            : base("members", logger, row => row.User.Id)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(memberService);
            ArgumentNullException.ThrowIfNull(invitationsFactory);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(dialogs);

            this.organizationId = context.Organization.Id;
            this.memberService = memberService;
            this.timeProvider = timeProvider;
            this.CanInviteMembers = context.Capabilities is { CanInviteMembers: true };
            this.CanViewOutsideCollaborators = context.Capabilities is { CanViewOutsideCollaborators: true };
            this.rights = new MemberRights(context.Capabilities is { CanChangeMemberRoles: true }, context.Capabilities is { CanManageMembers: true }, context.Account?.Id);
            this.CopyEmailCommand = ReactiveCommand.CreateFromObservable<MemberRowViewModel, RxVoid>(row => this.CopyEmail.Handle(row.User.Email));
            this.Disposables.AddRange([this.CopyEmailCommand, this.CopyEmailCommand.ThrownExceptions.Subscribe(exception => LogCopyFailure(logger, exception))]);

            if (this.CanInviteMembers)
            {
                this.Invitations = invitationsFactory();
                this.Disposables.Add(this.Invitations);
            }

            if (this.rights.CanChangeRoles)
            {
                this.ChangeRole = this.AttachRowDialog<IChangeMemberRoleDialogViewModel, OrganizationMember>(dialogs.ChangeRole, changed => this.ShowChanged(this.ChangeRole.Subject.User, changed));
            }

            if (this.CanManageMembers)
            {
                this.Access = this.AttachRowDialog<IMemberAccessDialogViewModel, User>(dialogs.Access, this.ShowUpdated);
                this.Remove = this.AttachRowDialog<IRemoveMemberDialogViewModel, Guid>(dialogs.Remove, this.RemoveRow);
                this.DeleteAccount = this.AttachRowDialog<IDeleteAccountDialogViewModel, Guid>(dialogs.DeleteAccount, this.RemoveRow);
                this.EditAccount = this.AttachRowDialog<IEditAccountDialogViewModel, User>(dialogs.EditAccount, this.ShowUpdated);
                this.CreateAccount = this.AttachDialog<ICreateAccountDialogViewModel, User>(dialogs.CreateAccount, created => this.InsertLoadedRow(this.CreateRow(created, this.timeProvider.GetUtcNow())));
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
        /// Gets a value indicating whether the current account may manage the accounts and the access of the members, which gives
        /// it the dialogs that do.
        /// </summary>
        public bool CanManageMembers => this.rights.CanManageMembers;

        /// <summary>
        /// Gets the confirmation that deactivates or reactivates a member, or <see langword="null" /> when the current account may
        /// not manage members.
        /// </summary>
        public IMemberAccessDialogViewModel Access { get; }

        /// <summary>
        /// Gets the confirmation that removes a member from the organization, or <see langword="null" /> when the current account
        /// may not manage members.
        /// </summary>
        public IRemoveMemberDialogViewModel Remove { get; }

        /// <summary>
        /// Gets the confirmation that deletes the account of a member, or <see langword="null" /> when the current account may not
        /// manage members.
        /// </summary>
        public IDeleteAccountDialogViewModel DeleteAccount { get; }

        /// <summary>
        /// Gets the dialog that creates an account, or <see langword="null" /> when the current account may not manage members.
        /// </summary>
        public ICreateAccountDialogViewModel CreateAccount { get; }

        /// <summary>
        /// Gets the dialog that changes the name of an account, or <see langword="null" /> when the current account may not manage
        /// members.
        /// </summary>
        public IEditAccountDialogViewModel EditAccount { get; }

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

            return result.Then(members => (IReadOnlyList<MemberRowViewModel>)[.. members.Select(member => this.CreateRow(member, now))]);
        }

        /// <summary>
        /// Logs that an email address could not be copied, because no view answered the request.
        /// </summary>
        /// <param name="logger">The logger.</param>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The email address could not be copied.")]
        private static partial void LogCopyFailure(ILogger logger, Exception exception);

        /// <summary>
        /// Creates the row of a person from their relationships.
        /// </summary>
        /// <param name="member">The person.</param>
        /// <param name="now">The current time, from which the last activity is told.</param>
        /// <returns>The row.</returns>
        private MemberRowViewModel CreateRow(User member, DateTimeOffset now)
        {
            return new MemberRowViewModel(member, this.organizationId, now, this.rights, this.BuildActions);
        }

        /// <summary>
        /// Builds the entries of the menu of a row, only those that the account may use on the person; every row has Copy email.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The entries.</returns>
        private List<RowAction<MemberRowViewModel>> BuildActions(MemberRowViewModel row)
        {
            List<RowAction<MemberRowViewModel>> actions = [];

            if (row.CanChangeRole)
            {
                actions.Add(new("Change role…", true, false, this.ChangeRole.OpenCommand));
            }

            actions.Add(new("Copy email", true, false, this.CopyEmailCommand));

            if (row.CanEditAccount)
            {
                actions.Add(new("Edit account…", true, false, this.EditAccount.OpenCommand));
            }

            if (row.CanDeactivate)
            {
                actions.Add(new("Deactivate", true, true, this.Access.OpenCommand));
            }

            if (row.CanReactivate)
            {
                actions.Add(new("Reactivate", true, false, this.Access.OpenCommand));
            }

            if (row.CanManageAccess)
            {
                actions.Add(new("Remove from organization…", true, true, this.Remove.OpenCommand));
                actions.Add(new("Delete account…", true, true, this.DeleteAccount.OpenCommand));
            }

            return actions;
        }

        /// <summary>
        /// Replaces the row of an updated account, which keeps the membership that the list shows.
        /// </summary>
        /// <param name="updated">The updated account.</param>
        private void ShowUpdated(User updated)
        {
            this.ShowChanged(updated, this.FindRow(updated.Id)?.Membership);
        }

        /// <summary>
        /// Replaces the row of a member by a row with their new account or role, in the same place.
        /// </summary>
        /// <param name="member">The account of the member.</param>
        /// <param name="membership">The membership of the member.</param>
        private void ShowChanged(User member, IOrganizationMember membership)
        {
            this.ReplaceRow(new MemberRowViewModel(member, membership, this.timeProvider.GetUtcNow(), this.rights, this.BuildActions));
        }
    }
}
