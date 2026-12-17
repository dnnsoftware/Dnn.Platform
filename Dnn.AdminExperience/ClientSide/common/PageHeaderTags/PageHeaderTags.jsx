import React, { Component } from "react";
import PropTypes from "prop-types";
import { Button, Collapsible, GridCell, MultiLineInputWithError, SvgIcons, SingleLineInputWithError } from "@dnnsoftware/dnn-react-common";
import "./style.less";

class PageHeaderTags extends Component {
    constructor(props) {
        super(props);
        this.state = {
            addingNew: false,
            editingIndex: -1,
            draft: { name: "", content: "" },
            triedToSubmit: false,
            draggedName: null,
            dropIndex: -1
        };
    }

    onOpenNewForm() {
        this.setState({
            addingNew: true,
            editingIndex: -1,
            draft: { name: "", content: "" },
            triedToSubmit: false
        });
    }

    onOpenEditForm(index) {
        const { value } = this.props;
        const opened = this.state.editingIndex === index;

        if (opened) {
            this.onCloseForm();
            return;
        }

        const item = (value || [])[index] || { name: "", content: "" };
        this.setState({
            addingNew: false,
            editingIndex: index,
            draft: { name: item.name || "", content: item.content || "" },
            triedToSubmit: false
        });
    }

    onCloseForm() {
        this.setState({
            addingNew: false,
            editingIndex: -1,
            draft: { name: "", content: "" },
            triedToSubmit: false
        });
    }

    onDelete(index) {
        const { onChange, value } = this.props;
        this.props.confirm(this.props.getString("PageHeaderTags_DeleteConfirm"), this.props.getString("PageHeaderTags_Delete"), this.props.getString("Cancel"), () => {
            onChange((value || []).filter((item, itemIndex) => itemIndex !== index));
            if (this.state.editingIndex === index) {
                this.onCloseForm();
            }
        });
    }

    onChangeField(key, event) {
        this.setState({
            draft: {
                ...this.state.draft,
                [key]: event.target.value
            }
        });
    }

    hasDuplicateName() {
        const { value } = this.props;
        const { draft, editingIndex } = this.state;
        const normalizedName = (draft.name || "").trim().toLowerCase();

        if (!normalizedName) {
            return false;
        }

        return (value || []).some((item, index) => index !== editingIndex && ((item.name || "").trim().toLowerCase() === normalizedName));
    }

    hasNameTooLong() {
        return ((this.state.draft.name || "").trim().length > 30);
    }

    onSave() {
        const { onChange, value } = this.props;
        const { addingNew, editingIndex, draft } = this.state;
        const nextDraft = {
            name: (draft.name || "").trim(),
            content: draft.content || ""
        };

        this.setState({ triedToSubmit: true, draft: nextDraft });

        if (!nextDraft.name || !nextDraft.content.trim() || this.hasDuplicateName() || this.hasNameTooLong()) {
            return;
        }

        const nextValue = [...(value || [])];
        if (addingNew) {
            nextValue.push(nextDraft);
        }
        else if (editingIndex >= 0) {
            nextValue[editingIndex] = nextDraft;
        }

        onChange(nextValue);
        this.onCloseForm();
    }

    renderEditor(isOpened) {
        const { draft, triedToSubmit } = this.state;
        const duplicateName = this.hasDuplicateName();
        const nameTooLong = this.hasNameTooLong();

        return <Collapsible accordion={true} isOpened={isOpened} className="editTag">
            <div className="editTag-body">
                <GridCell>
                    <GridCell columnSize={60}>
                        <SingleLineInputWithError
                            style={{ width: "100%" }}
                            label={this.props.getString("PageHeaderTags_Name")}
                            value={draft.name}
                            onChange={this.onChangeField.bind(this, "name")}
                            maxLength={30}
                            error={triedToSubmit && (!draft.name || duplicateName || nameTooLong)}
                            errorMessage={!draft.name ? this.props.getString("PageHeaderTags_NameRequired") : duplicateName ? this.props.getString("PageHeaderTags_NameDuplicate") : this.props.getString("PageHeaderTags_NameTooLong")}
                        />
                    </GridCell>
                    <GridCell columnSize={95}>
                        <MultiLineInputWithError
                            label={this.props.getString("PageHeaderTags_Content")}
                            value={draft.content}
                            onChange={this.onChangeField.bind(this, "content")}
                            error={triedToSubmit && !draft.content.trim()}
                            errorMessage={this.props.getString("PageHeaderTags_ContentRequired")}
                        />
                    </GridCell>
                </GridCell>
                <div className="buttons-box" style={{ float: "left", margin: "0 0 20px 0" }}>
                    <Button type="secondary" onClick={this.onCloseForm.bind(this)}>
                        {this.props.getString("Cancel")}
                    </Button>
                    <Button type="primary" onClick={this.onSave.bind(this)}>
                        {this.props.getString("Save")}
                    </Button>
                </div>
                <div style={{ clear: "both" }} />
            </div>
        </Collapsible>;
    }

    renderAddRow() {
        const { addingNew } = this.state;

        if (!addingNew) {
            return null;
        }

        return <div className="tagRow row-opened">
            <GridCell columnSize={90}>-</GridCell>
            <GridCell columnSize={10}>
                <div className="extension-action-hidden" />
            </GridCell>
            {this.renderEditor(true)}
        </div>;
    }

    moveTag(from, to) {
        const { value, onChange } = this.props;
        if (from < 0 || to < 0 || to >= value.length || from === to) {
            return;
        }

        const reordered = [...value];
        const [tag] = reordered.splice(from, 1);
        reordered.splice(to, 0, tag);
        onChange(reordered);
    }

    renderRows() {
        const { value } = this.props;
        const { editingIndex, addingNew, draggedName, dropIndex } = this.state;

        if (!value || value.length === 0) {
            return null;
        }

        return value.map((item, index) => {
            const opened = editingIndex === index;

            const canMove = !addingNew && editingIndex === -1 && value.length > 1;
            const moveUp = this.props.getString("PageHeaderTags_MoveUp").replace("{0}", item.name);
            const moveDown = this.props.getString("PageHeaderTags_MoveDown").replace("{0}", item.name);

            return <div className={`tagRow${opened ? " row-opened" : ""}${dropIndex === index ? " drop-target" : ""}`} key={item.name}
                onDragOver={event => {
                    if (draggedName !== null) {
                        event.preventDefault();
                        event.dataTransfer.dropEffect = "move";
                        if (dropIndex !== index) {
                            this.setState({ dropIndex: index });
                        }
                    }
                }}
                onDrop={event => {
                    if (draggedName !== null) {
                        event.preventDefault();
                        this.moveTag(value.findIndex(tag => tag.name === draggedName), index);
                        this.setState({ draggedName: null, dropIndex: -1 });
                    }
                }}>
                <div className="tag-row-content">
                    <div className="tag-name" draggable={canMove}
                        onDragStart={event => {
                            event.dataTransfer.effectAllowed = "move";
                            event.dataTransfer.setData("text/plain", item.name);
                            this.setState({ draggedName: item.name });
                        }}
                        onDragEnd={() => this.setState({ draggedName: null, dropIndex: -1 })}>
                        {canMove && <span className="tag-grip" aria-hidden="true"><SvgIcons.DragRowIcon /></span>}
                        {item.name}
                    </div>
                    {!opened && <div className="tag-actions">
                        {canMove && <button type="button" disabled={index === 0} title={moveUp} aria-label={moveUp}
                            onClick={() => this.moveTag(index, index - 1)}><SvgIcons.ArrowUpIcon /></button>}
                        {canMove && <button type="button" disabled={index === value.length - 1} title={moveDown} aria-label={moveDown}
                            onClick={() => this.moveTag(index, index + 1)}><SvgIcons.ArrowDownIcon /></button>}
                        <div className="extension-action" onClick={this.onOpenEditForm.bind(this, index)}><SvgIcons.EditIcon /></div>
                        <div className="extension-action" onClick={this.onDelete.bind(this, index)}><SvgIcons.TrashIcon /></div>
                    </div>}
                </div>
                {opened && this.renderEditor(true)}
            </div>;
        });
    }

    render() {
        const { label } = this.props;
        const { addingNew } = this.state;

        return <div className="page-header-tags">
            <div className="addItemRow">
                <div className="sectionTitle">{label}</div>
                <div className={`AddItemBox${addingNew ? " active" : ""}`} onClick={!addingNew ? this.onOpenNewForm.bind(this) : undefined}>
                    <div className={`add-icon${addingNew ? " active" : ""}`}><SvgIcons.AddIcon /></div>
                    {this.props.getString("PageHeaderTags_AddTag")}
                </div>
            </div>
            <div className="tag-table">
                <div className="header-row">
                    <GridCell columnSize={90}>{this.props.getString("PageHeaderTags_Name")}</GridCell>
                    <GridCell columnSize={10} />
                </div>
                {this.renderAddRow()}
                {this.renderRows()}
            </div>
        </div>;
    }
}

PageHeaderTags.propTypes = {
    label: PropTypes.string.isRequired,
    getString: PropTypes.func.isRequired,
    confirm: PropTypes.func.isRequired,
    onChange: PropTypes.func.isRequired,
    value: PropTypes.array
};

export default PageHeaderTags;
