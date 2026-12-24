using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // Cold importers may have a shader object before its property table has
    // been built (especially under -nographics). A Material.Set* call can then
    // succeed without creating a serialized override. Write/verify the actual
    // saved key-value pair, so the build collects its texture dependencies.
    internal static class IslandMaterialBindings
    {
        internal static Shader RequireShader(AssetImportContext context, string path)
        {
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/IslandMaterialBindings.cs");
            context.DependsOnSourceAsset(path);
            context.DependsOnArtifact(path);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (!shader) throw new InvalidDataException("Missing island shader: "+path);
            return shader;
        }

        static SerializedProperty Entry(SerializedObject material, string table, string key, bool create)
        {
            var entries=material.FindProperty("m_SavedProperties."+table);
            if (entries==null || !entries.isArray)
                throw new InvalidDataException("Unsupported Unity material schema: "+table);
            for(int i=0;i<entries.arraySize;i++)
            {
                var pair=entries.GetArrayElementAtIndex(i);
                if (pair.FindPropertyRelative("first").stringValue==key)
                    return pair.FindPropertyRelative("second");
            }
            if (!create) return null;
            int index=entries.arraySize;
            entries.arraySize=index+1;
            var added=entries.GetArrayElementAtIndex(index);
            added.FindPropertyRelative("first").stringValue=key;
            return added.FindPropertyRelative("second");
        }

        internal static void BindMap(this Material material,string key,Texture texture)
        {
            if(!texture) throw new InvalidDataException($"Missing {material.name}.{key} texture.");
            if(material.HasProperty(key)) material.SetTexture(key,texture);
            using var data=new SerializedObject(material);
            var entry=Entry(data,"m_TexEnvs",key,true);
            if (!data.hasModifiedProperties && entry.FindPropertyRelative("m_Texture").objectReferenceValue==texture) return;
            entry.FindPropertyRelative("m_Texture").objectReferenceValue=texture;
            entry.FindPropertyRelative("m_Scale").vector2Value=Vector2.one;
            entry.FindPropertyRelative("m_Offset").vector2Value=Vector2.zero;
            data.ApplyModifiedPropertiesWithoutUndo();
            data.Update();
            var saved=Entry(data,"m_TexEnvs",key,false);
            if(saved==null || saved.FindPropertyRelative("m_Texture").objectReferenceValue!=texture)
                throw new InvalidDataException($"Could not serialize {material.name}.{key} ({texture.name}).");
        }

        internal static void BindValue(this Material material,string key,float value)
        {
            if(material.HasProperty(key)) material.SetFloat(key,value);
            using var data=new SerializedObject(material);
            var entry=Entry(data,"m_Floats",key,true);
            entry.floatValue=value;
            // Inserting an array element can copy the previous element's
            // value. Even an identical value still requires an Apply here.
            if(data.hasModifiedProperties) data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
